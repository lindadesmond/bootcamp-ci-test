using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Payroll.Domain;
using Payroll.Hosting;

namespace Payroll.Checks;

// Known answers for Week 10 Track A: forms, model binding, validation and
// partial views. The app is started for real; a client that keeps cookies
// (as a browser does) opens each form, takes its anti-forgery token, and
// posts it back. The checks add ONE employee (SF015) to the checks'
// database, correct their details and record that they left.
public static partial class Checks
{
    private const string NewId = "SF015";

    private static async Task Week10Async(string connectionString)
    {
        WebApplication app = await StartMvcAsync(Settings(connectionString));
        try
        {
            using FormClient browser = new(Address(app));
            Section("Week 10: forms and model binding");
            FormRoutes(app);
            await AddFormAsync(browser);
            await AddingAsync(browser, connectionString);
            Section("Week 10: validation, in the browser and on the server");
            await ServerValidationAsync(browser, connectionString);
            await ClientValidationAsync(browser);
            Section("Week 10: partial views, edit and leave");
            Partials();
            await EditingAsync(browser);
            await LeavingAsync(browser);
        }
        finally
        {
            await app.StopAsync();
            await app.DisposeAsync();
        }
        Section("Week 10: your own check");
        await MyFormCheckAsync(connectionString);
    }

    private static void FormRoutes(WebApplication app)
    {
        List<string> routes = app.Services
            .GetRequiredService<EndpointDataSource>().Endpoints
            .OfType<RouteEndpoint>()
            .Where(e => e.Metadata.GetMetadata<ControllerActionDescriptor>()
                is { ControllerName: "Employees" })
            .Select(e => $"{e.Metadata.GetMetadata<ControllerActionDescriptor>()!
                .ActionName} {e.RoutePattern.RawText}")
            .ToList();
        string[] expected =
        [
            "Create employees/new", "Edit employees/{id:length(5)}/edit",
            "Leave employees/{id:length(5)}/leave",
            "StaffIdFree employees/staff-id-free",
        ];
        Expect("The form routes: new, {id}/edit, {id}/leave, staff-id-free",
            "(none)",
            () => Problems(expected.Where(e => !routes.Contains(e))));
        Expect("Each form has a GET (show it) and a POST (receive it)",
            "Create 2, Edit 2, Leave 2",
            () => string.Join(", ", new[] { "Create", "Edit", "Leave" }
                .Select(a => $"{a} {routes.Count(r => r.StartsWith(a + " "))}")));
    }

    private static async Task AddFormAsync(FormClient browser)
    {
        (int status, string html, _) = await browser.GetAsync("/employees/new");
        Expect("GET /employees/new: 200, a form that posts to /employees/new",
            "200 post /employees/new",
            () =>
            {
                // From <main> on: the header has a sign-out form (Week 11)
                string page = html[html.IndexOf("<main")..];
                return $"{status} {Attribute(page, "form", "method")} " +
                    Attribute(page, "form", "action");
            });
        Expect("The form carries the anti-forgery token", true,
            () => html.Contains("name=\"__RequestVerificationToken\""));
        Expect("asp-for names each field after its property", "(none)",
            () => Problems(new[] { "StaffId", "Name", "Department", "Kind",
                    "HireDate", "AnnualRent", "Basic", "Housing", "Transport",
                    "Other", "JoinsNhf", "DailyRate" }
                .Where(f => !html.Contains($"name=\"{f}\""))));
        Expect("The department list: a prompt and the 5 departments", 6,
            () => Regex.Matches(Regex.Match(html,
                "<select[^>]*name=\"Department\".*?</select>",
                RegexOptions.Singleline).Value, "<option").Count);
        Expect("The hire date is an <input type=\"date\">", "date",
            () => Attribute(Input(html, "HireDate"), "input", "type"));
        await ExpectAsync("The list page links to the form",
            "/employees/new",
            async () => Regex.Match((await browser.GetAsync("/employees")).Html,
                "href=\"(/employees/new)\"").Groups[1].Value);
    }

    private static async Task AddingAsync(FormClient browser,
        string connectionString)
    {
        await ExpectAsync("A POST without the anti-forgery token: 400", 400,
            async () => (await browser.PostAsync("/employees/new",
                Joiner(), withToken: false)).Status);
        (int status, _, string? location) = await browser.PostAsync(
            "/employees/new", Joiner().Append(("Status", "Exited")));
        Expect("A good form: 302, redirect to the new record " +
            "(Post/Redirect/Get)", $"302 /employees/{NewId}",
            () => $"{status} {location}");
        string details = (await browser.GetAsync($"/employees/{NewId}")).Html;
        Expect("The next page shows the message (TempData)",
            $"Added {NewId} Fatima Garba",
            () => Text(Regex.Match(details, "id=\"message\">(.*?)<")
                .Groups[1].Value));
        Expect("Saved: salaried, ₦320,000.00 a month, Active", "320,000.00 " +
            "Active",
            () => $"{Regex.Match(Text(details), "₦([0-9,.]+) a month").Groups[1]
                .Value} {Regex.Match(details, "id=\"status\">(.*?)<")
                .Groups[1].Value}");
        Expect("A field the form does not have (Status=Exited) was ignored",
            "Active",
            () => Regex.Match(details, "id=\"status\">(.*?)<").Groups[1].Value);
        await ExpectAsync("The message shows once: gone on the next page", false,
            async () => (await browser.GetAsync($"/employees/{NewId}")).Html
                .Contains("id=\"message\""));
        await ExpectAsync("The service saw it: FindAsync finds Fatima", "Sales",
            async () => (await EmployeeServiceAsync(connectionString,
                s => s.FindAsync(NewId))).Value.Department);
    }

    private static async Task ServerValidationAsync(FormClient browser,
        string connectionString)
    {
        (int status, string html, _) = await browser.PostAsync("/employees/new",
            [("StaffId", "sf16"), ("Name", ""), ("Department", ""),
             ("Kind", "Weekly"), ("AnnualRent", "0")]);
        Expect("A broken form comes back (200, no redirect) with an error " +
            "per field", "200 Department HireDate Kind Name StaffId",
            () => $"{status} {string.Join(' ', ErrorFields(html).Order())}");
        Expect("What was typed is kept", "sf16",
            () => Attribute(Input(html, "StaffId"), "input", "value"));
        await ExpectAsync("Nothing was saved", "employee.missing",
            async () => (await EmployeeServiceAsync(connectionString,
                s => s.FindAsync("SF016"))).Error?.Code);

        async Task<string> ErrorAsync(params (string, string)[] changes)
        {
            Dictionary<string, string> fields = Joiner()
                .ToDictionary(f => f.Name, f => f.Value);
            foreach ((string name, string value) in changes)
            {
                fields[name] = value;
            }
            string page = (await browser.PostAsync("/employees/new",
                fields.Select(f => (f.Key, f.Value)))).Html;
            return string.Join(" | ", Errors(page).Select(e =>
                $"{e.Field}: {e.Message}"));
        }

        await ExpectAsync("Validate(): salaried staff need a basic pay",
            "Basic: Salaried staff need a basic monthly pay",
            () => ErrorAsync(("StaffId", "SF016"), ("Basic", "")));
        await ExpectAsync("Validate(): daily-paid staff have no monthly pay",
            "Basic: Daily-paid staff have no monthly pay",
            () => ErrorAsync(("StaffId", "SF016"), ("Kind", "Daily"),
                ("DailyRate", "6000")));
        await ExpectAsync("The service's rule, next to its field: the id is " +
            "taken", $"StaffId: There is already an employee {NewId}",
            () => ErrorAsync());
        await ExpectAsync("...a month already paid, next to the hire date",
            "HireDate: The hire date must be after 2027-03-31: that month " +
            "has already been paid",
            () => ErrorAsync(("StaffId", "SF016"), ("HireDate", "2027-03-01")));
        await ExpectAsync("...an unknown department, next to the department",
            "Department: There is no department 'Space'",
            () => ErrorAsync(("StaffId", "SF016"), ("Department", "Space")));
        await ExpectAsync("A number too big for its [Range]",
            "AnnualRent: The field Annual rent (₦) must be between 0 and " +
            "100000000.",
            () => ErrorAsync(("StaffId", "SF016"),
                ("AnnualRent", "900000000")));
    }

    private static async Task ClientValidationAsync(FormClient browser)
    {
        string html = (await browser.GetAsync("/employees/new")).Html;
        string staffId = Input(html, "StaffId");
        Expect("The browser gets the same rules: data-val-required, -regex, " +
            "-remote", "True True /employees/staff-id-free",
            () => $"{staffId.Contains("data-val-required")} " +
                $"{staffId.Contains("data-val-regex-pattern")} " +
                $"{Attribute(staffId, "input", "data-val-remote-url")}");
        Expect("Name: data-val-length-max=\"100\"; rent: data-val-range",
            "100 True",
            () => $"{Attribute(Input(html, "Name"), "input",
                "data-val-length-max")} " +
                $"{Input(html, "AnnualRent").Contains("data-val-range")}");
        Expect("The page loads jQuery, jQuery Validate and the unobtrusive " +
            "adapter", "(none)",
            () => Problems(new[] { "jquery.min.js", "jquery.validate.min.js",
                    "jquery.validate.unobtrusive.min.js" }
                .Where(s => !Regex.IsMatch(html, $"<script src=\"[^\"]*{
                    Regex.Escape(s)}"))));
        await ExpectAsync("...and those files are served", "200 200 200",
            async () => string.Join(' ',
                (await browser.GetAsync("/lib/jquery/dist/jquery.min.js"))
                    .Status,
                (await browser.GetAsync(
                    "/lib/jquery-validation/dist/jquery.validate.min.js"))
                    .Status,
                (await browser.GetAsync("/lib/jquery-validation-unobtrusive/" +
                    "dist/jquery.validate.unobtrusive.min.js")).Status));
        await ExpectAsync("[Remote]: SF001 is taken, SF099 is free",
            "\"SF001 is already taken\" true",
            async () =>
                $"{(await browser.GetAsync("/employees/staff-id-free?StaffId=SF001"))
                    .Html} " +
                $"{(await browser.GetAsync("/employees/staff-id-free?StaffId=SF099"))
                    .Html}");
    }

    private static void Partials()
    {
        string views = Path.Combine(ProjectFolder("Payroll.Mvc"), "Views");
        string Read(string file)
        {
            string path = Path.Combine(views, file);
            return File.Exists(path) ? File.ReadAllText(path) : "";
        }
        Expect("Create and Edit share the fields: <partial name=" +
            "\"_EmployeeFields\">", "True True True",
            () => $"{File.Exists(Path.Combine(views, "Employees",
                "_EmployeeFields.cshtml"))} " +
                $"{Read("Employees/Create.cshtml").Contains(
                    "<partial name=\"_EmployeeFields\"")} " +
                $"{Read("Employees/Edit.cshtml").Contains(
                    "<partial name=\"_EmployeeFields\"")}");
        Expect("The layout shows the message: <partial name=\"_StatusMessage\">",
            true,
            () => Read("Shared/_Layout.cshtml")
                .Contains("<partial name=\"_StatusMessage\""));
    }

    private static async Task EditingAsync(FormClient browser)
    {
        string form = (await browser.GetAsync($"/employees/{NewId}/edit")).Html;
        Expect("Edit: the form is filled in; the staff id is not a field",
            "Fatima Garba False",
            () => $"{Text(Attribute(Input(form, "Name"), "input", "value"))} " +
                $"{form.Contains("name=\"StaffId\"")}");
        await ExpectAsync("Edit without the token: 400", 400,
            async () => (await browser.PostAsync($"/employees/{NewId}/edit",
                [("Name", "X")], withToken: false)).Status);
        await ExpectAsync("An empty name comes back with its error, unsaved",
            "Name Fatima Garba",
            async () =>
            {
                string page = (await browser.PostAsync(
                    $"/employees/{NewId}/edit", [("Name", ""),
                        ("Department", "Sales"), ("AnnualRent", "0")])).Html;
                string details = (await browser.GetAsync(
                    $"/employees/{NewId}")).Html;
                return $"{string.Join(' ', ErrorFields(page))} " +
                    Text(Regex.Match(details, "<h1>(.*?) <small")
                        .Groups[1].Value);
            });
        await ExpectAsync("A good edit: 302, then the new name and department",
            "302 Fatima Garba-Bello HR",
            async () =>
            {
                (int status, _, _) = await browser.PostAsync(
                    $"/employees/{NewId}/edit", [("Name", "Fatima Garba-Bello"),
                        ("Department", "HR"), ("AnnualRent", "600000")]);
                string details = (await browser.GetAsync(
                    $"/employees/{NewId}")).Html;
                return $"{status} " +
                    $"{Text(Regex.Match(details, "<h1>(.*?) <small").Groups[1]
                        .Value)} " +
                    $"{Regex.Match(details, "department=([A-Za-z]+)\"")
                        .Groups[1].Value}";
            });
        await ExpectAsync("Edit someone who does not exist: 404", 404,
            async () => (await browser.GetAsync("/employees/SF999/edit"))
                .Status);
    }

    private static async Task LeavingAsync(FormClient browser)
    {
        string confirm = (await browser.GetAsync($"/employees/{NewId}/leave"))
            .Html;
        Expect("Leave: a confirmation page that names the person, with a " +
            "date field", "True date",
            () => $"{Text(confirm).Contains("Fatima Garba-Bello")} " +
                $"{Attribute(Input(confirm, "LastDay"), "input", "type")}");
        await ExpectAsync("Leaving in a month already paid: the error is next " +
            "to the date", "LastDay",
            async () => string.Join(' ', ErrorFields((await browser.PostAsync(
                "/employees/SF001/leave", [("LastDay", "2027-03-15")])).Html)));
        await ExpectAsync("A good date: 302; Exited, with the message",
            "302 Exited Fatima Garba-Bello left on 30 April 2027",
            async () =>
            {
                (int status, _, _) = await browser.PostAsync(
                    $"/employees/{NewId}/leave", [("LastDay", "2027-04-30")]);
                string details = (await browser.GetAsync(
                    $"/employees/{NewId}")).Html;
                return $"{status} " +
                    $"{Regex.Match(details, "id=\"status\">(.*?)<").Groups[1]
                        .Value} " +
                    $"{Text(Regex.Match(details, "id=\"message\">(.*?)<")
                        .Groups[1].Value)}";
            });
        await ExpectAsync("Someone who has left: no Edit or Leave buttons",
            false,
            async () => (await browser.GetAsync($"/employees/{NewId}")).Html
                .Contains($"/employees/{NewId}/edit"));
        await ExpectAsync("Leaving twice: an error for the whole form",
            $"{NewId} left on 2027-04-30: the record can no longer be changed",
            async () => Text(Regex.Match((await browser.PostAsync(
                    $"/employees/{NewId}/leave", [("LastDay", "2027-05-31")]))
                .Html, "validation-summary-errors.*?<li>(.*?)</li>",
                RegexOptions.Singleline).Groups[1].Value));
    }

    // Earlier weeks: a check of your own for a form (MyFormCheckAsync)
    private static async Task MyFormCheckAsync(string connectionString)
    {
        WebApplication app = await StartMvcAsync(Settings(connectionString));
        try
        {
            using FormClient browser = new(Address(app));
            await ExpectAsync("MyFormCheck: a daily rate of 0 is refused",
                "DailyRate",
                async () => string.Join(' ', ErrorFields((await browser
                    .PostAsync("/employees/new", [("StaffId", "CW050"),
                        ("Name", "Sani Musa"), ("Department", "Warehouse"),
                        ("Kind", "Daily"), ("HireDate", "2027-04-01"),
                        ("AnnualRent", "0"), ("DailyRate", "0")])).Html)));
        }
        finally
        {
            await app.StopAsync();
            await app.DisposeAsync();
        }
    }

    // ---- helpers ----

    // Fatima joins Sales on 1 April 2027 (after the last paid month)
    private static IEnumerable<(string Name, string Value)> Joiner() =>
    [
        ("StaffId", NewId), ("Name", "Fatima Garba"), ("Department", "Sales"),
        ("Kind", "Salaried"), ("HireDate", "2027-04-01"), ("AnnualRent", "0"),
        ("Basic", "200000"), ("Housing", "80000"), ("Transport", "40000"),
        ("Other", "0"), ("JoinsNhf", "true"),
    ];

    private static async Task<Result<T>> EmployeeServiceAsync<T>(
        string connectionString, Func<EmployeeService, Task<Result<T>>> ask)
    {
        ServiceCollection services = new();
        services.AddLogging();
        services.AddPayroll(Settings(connectionString));
        await using ServiceProvider provider = Provider(services, false);
        await using AsyncServiceScope scope = provider.CreateAsyncScope();
        return await ask(scope.ServiceProvider
            .GetRequiredService<EmployeeService>());
    }

    // The <input name="..."> tag (or "" if there is none)
    private static string Input(string html, string name) =>
        Regex.Match(html, $"<input[^>]*name=\"{name}\"[^>]*>").Value;

    // One attribute of the first <tag ...> in the text
    private static string Attribute(string html, string tag, string name) =>
        Regex.Match(Regex.Match(html, $"<{tag}[^>]*>").Value,
            $"\\s{name}=\"([^\"]*)\"").Groups[1].Value;

    // The server's errors: each field-validation-error span, with its field
    private static List<(string Field, string Message)> Errors(string html) =>
        Regex.Matches(html, "<span class=\"text-danger field-validation-error\"" +
                " data-valmsg-for=\"([^\"]+)\"[^>]*>(.*?)</span>",
                RegexOptions.Singleline)
            .Select(m => (m.Groups[1].Value, Text(m.Groups[2].Value).Trim()))
            .ToList();

    private static List<string> ErrorFields(string html) =>
        Errors(html).Select(e => e.Field).ToList();

    // A browser, as far as forms need one: keeps cookies (the anti-forgery
    // cookie, TempData), does not follow redirects (the checks look at
    // them), and posts each form with the token from its own page
    private sealed class FormClient : IDisposable
    {
        private readonly HttpClient _http;

        public FormClient(string address)
        {
            _http = new HttpClient(new HttpClientHandler
            {
                CookieContainer = new CookieContainer(),
                AllowAutoRedirect = false,
            })
            { BaseAddress = new(address) };
        }

        public async Task<(int Status, string Html, string? Location)>
            GetAsync(string url)
        {
            using HttpResponseMessage r = await _http.GetAsync(url);
            return ((int)r.StatusCode, await r.Content.ReadAsStringAsync(),
                r.Headers.Location?.OriginalString);
        }

        // Opens the form at url first (as a person would) for its token
        public async Task<(int Status, string Html, string? Location)>
            PostAsync(
                string url,
                IEnumerable<(string Name, string Value)> fields,
                bool withToken = true)
        {
            List<KeyValuePair<string, string>> form = fields
                .Select(f => new KeyValuePair<string, string>(f.Name, f.Value))
                .ToList();
            if (withToken)
            {
                string page = (await GetAsync(url)).Html;
                form.Add(new("__RequestVerificationToken", Regex.Match(page,
                    "name=\"__RequestVerificationToken\" type=\"hidden\" " +
                    "value=\"([^\"]+)\"").Groups[1].Value));
            }
            using HttpResponseMessage r = await _http.PostAsync(url,
                new FormUrlEncodedContent(form));
            return ((int)r.StatusCode, await r.Content.ReadAsStringAsync(),
                r.Headers.Location?.OriginalString);
        }

        public void Dispose() => _http.Dispose();
    }
}
