using System.Net;
using System.Reflection;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Razor;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Payroll.Domain;
using Payroll.Hosting;
using Payroll.Mvc;
using Payroll.Mvc.Controllers;
using Payroll.Mvc.Models;

namespace Payroll.Checks;

// Known answers for Week 9 Track A: the employee directory, then the MVC app
// itself - started for real on a free port, and asked for its pages like a
// browser would. The pages are HTML, so the checks look for the parts that
// matter: table rows, links, the count line, the title.
public static partial class Checks
{
    private static readonly Assembly MvcCode = typeof(PayrollMvc).Assembly;

    private static async Task Week9Async(string connectionString)
    {
        Section("Week 9: the employee directory");
        Searches();
        await DirectoryAsync(connectionString);

        WebApplication app = await StartMvcAsync(Settings(connectionString));
        try
        {
            using HttpClient http = new() { BaseAddress = new(Address(app)) };
            Section("Week 9: controllers and routing");
            Routes(app);
            await ListPagesAsync(http);
            await DetailsPagesAsync(http);
            Section("Week 9: view models and strongly-typed views");
            StronglyTyped();
            await ViewsAsync(http);
            Section("Week 9: the layout and the request flow");
            await LayoutAsync(http);
        }
        finally
        {
            await app.StopAsync();
            await app.DisposeAsync();
        }
        MvcLayers();
        Section("Week 9: your own check");
        await MyPageCheckAsync(connectionString);
    }

    private static void Searches()
    {
        Expect("EmployeeSearch: page 0 is refused", "search.page",
            () => EmployeeSearch.Create(null, null, page: 0).Error?.Code);
        Expect("EmployeeSearch: 51 a page is refused", "search.pageSize",
            () => EmployeeSearch.Create(null, null, 1, 51).Error?.Code);
        Expect("EmployeeSearch: blank text means 'not given'", "null null",
            () =>
            {
                EmployeeSearch s = EmployeeSearch.Create("  ", "   ").Value;
                return $"{s.Department ?? "null"} {s.Text ?? "null"}";
            });
        Expect("Staff ids: SF001 yes; sf001, SF01, SF0011 no",
            "True False False False",
            () => string.Join(' ', new[] { "SF001", "sf001", "SF01", "SF0011" }
                .Select(StaffId.IsValid)));
    }

    private static async Task DirectoryAsync(string connectionString)
    {
        ServiceCollection services = new();
        services.AddLogging();
        services.AddPayroll(Settings(connectionString));
        await using ServiceProvider provider = Provider(services, false);

        async Task<T> Ask<T>(Func<EmployeeService, Task<T>> question)
        {
            await using AsyncServiceScope scope = provider.CreateAsyncScope();
            return await question(scope.ServiceProvider
                .GetRequiredService<EmployeeService>());
        }

        await ExpectAsync("Departments, A to Z",
            "Finance HR Operations Sales Warehouse",
            async () => string.Join(' ', await Ask(s => s.DepartmentsAsync())));
        await ExpectAsync("Everyone: 20 people, 10 on page 1 of 2", "20 10 2",
            async () =>
            {
                Page<EmployeeSummary> p =
                    (await Ask(s => s.SearchAsync(null, null))).Value;
                return $"{p.TotalCount} {p.Items.Count} {p.TotalPages}";
            });
        await ExpectAsync("Page 2 is the other 10, ordered by name",
            "10 Musa Bello",
            async () =>
            {
                Page<EmployeeSummary> p =
                    (await Ask(s => s.SearchAsync(null, null, 2))).Value;
                return $"{p.Items.Count} {p.Items[3].Name}";
            });
        await ExpectAsync("Warehouse only: 7 people", "7 Warehouse",
            async () =>
            {
                Page<EmployeeSummary> p = (await Ask(s =>
                    s.SearchAsync("Warehouse", null))).Value;
                return $"{p.TotalCount} " + string.Join(',',
                    p.Items.Select(e => e.Department).Distinct());
            });
        await ExpectAsync("Search 'ade': part of a name",
            "Bisi Alade, Kunle Adebayo, Ngozi Adeyemi",
            async () => string.Join(", ", (await Ask(s =>
                s.SearchAsync(null, "ade"))).Value.Items.Select(e => e.Name)));
        await ExpectAsync("Search 'CW00': the start of a staff id", 7,
            async () => (await Ask(s => s.SearchAsync(null, "CW00")))
                .Value.TotalCount);
        await ExpectAsync("Search '%': a wildcard is just a character", 0,
            async () => (await Ask(s => s.SearchAsync(null, "%")))
                .Value.TotalCount);
        await ExpectAsync("Status: an exit date means Exited",
            "Exited 2027-03-19",
            async () =>
            {
                EmployeeProfile p = (await Ask(s => s.FindAsync("SF003"))).Value;
                return $"{p.Status} {p.ExitDate:yyyy-MM-dd}";
            });
        await ExpectAsync("Pay now: salaried total, casual daily rate",
            "420000 6500",
            async () =>
            {
                EmployeeProfile a = (await Ask(s => s.FindAsync("SF001"))).Value;
                EmployeeProfile c = (await Ask(s => s.FindAsync("CW001"))).Value;
                return $"{a.Salary!.Monthly:0} {c.DailyRate!.Rate:0}";
            });
        await ExpectAsync("Unknown and badly-typed ids fail with a code",
            "employee.missing employee.id",
            async () =>
                $"{(await Ask(s => s.FindAsync("SF999"))).Error?.Code} " +
                $"{(await Ask(s => s.FindAsync("sf001"))).Error?.Code}");
        await ExpectAsync("Payslips: Amaka has 3, oldest first",
            "2027-01 2027-02 2027-03",
            async () => string.Join(' ', (await Ask(s =>
                s.PayslipsAsync("SF001"))).Value.Select(p => p.Month)));
        await ExpectAsync("Payslips: Ibrahim joined in March, so 1", 1,
            async () => (await Ask(s => s.PayslipsAsync("SF014"))).Value.Count);
    }

    // The route table, read from the running app
    private static void Routes(WebApplication app)
    {
        Dictionary<string, string> routes = app.Services
            .GetRequiredService<EndpointDataSource>().Endpoints
            .OfType<RouteEndpoint>()
            .Select(e => (e, a: e.Metadata
                .GetMetadata<ControllerActionDescriptor>()))
            .Where(x => x.a is not null)
            .GroupBy(x => $"{x.a!.ControllerName}.{x.a.ActionName}")
            .ToDictionary(g => g.Key,
                g => g.First().e.RoutePattern.RawText ?? "");
        string Route(string action) =>
            routes.TryGetValue(action, out string? r) ? r : "(no route)";

        Expect("Employees.Index is at employees", "employees",
            () => Route("Employees.Index"));
        Expect("Employees.Details: employees/{id:length(5)}",
            "employees/{id:length(5)}", () => Route("Employees.Details"));
        Expect("Runs.Details: runs/{month:length(7)}", "runs/{month:length(7)}",
            () => Route("Runs.Details"));
        Expect("Home keeps the conventional route",
            "{controller=Home}/{action=Index}/{id?}",
            () => Route("Home.Index"));
    }

    private static async Task ListPagesAsync(HttpClient http)
    {
        await ExpectAsync("GET /employees: 200, 10 rows, '20 employees'",
            "200 10 20 employees",
            async () =>
            {
                (int status, string html) = await PageAsync(http, "/employees");
                return $"{status} {Rows(html)} {CountLine(html)}";
            });
        await ExpectAsync("?department=Warehouse: 7 rows, said in the count",
            "7 7 employees in Warehouse",
            async () =>
            {
                (_, string html) = await PageAsync(http,
                    "/employees?department=Warehouse");
                return $"{Rows(html)} {CountLine(html)}";
            });
        await ExpectAsync("The department filter stays selected",
            true,
            async () => (await PageAsync(http,
                "/employees?department=Warehouse")).Html.Contains(
                "<option selected=\"selected\" value=\"Warehouse\">"));
        await ExpectAsync("?page=2: the other 10", 10,
            async () => Rows((await PageAsync(http, "/employees?page=2")).Html));
        await ExpectAsync("Page links keep the search: Next has q=a",
            true,
            async () => Regex.IsMatch((await PageAsync(http,
                "/employees?q=a")).Html,
                "href=\"/employees\\?page=2&amp;q=a\">Next"));
        await ExpectAsync("Nobody matches: a message, no table",
            "0 Nobody matches",
            async () =>
            {
                (_, string html) = await PageAsync(http, "/employees?q=zzz");
                return $"{Rows(html)} " +
                    (html.Contains("Nobody matches") ? "Nobody matches" : "");
            });
        await ExpectAsync("?page=0: 400 Bad Request", 400,
            async () => (await PageAsync(http, "/employees?page=0")).Status);
    }

    private static async Task DetailsPagesAsync(HttpClient http)
    {
        await ExpectAsync("GET /employees/SF001: 200, 3 payslips",
            "200 3",
            async () =>
            {
                (int status, string html) = await PageAsync(http,
                    "/employees/SF001");
                return $"{status} {Rows(html) - 0}";
            });
        await ExpectAsync("The details page totals the net pay",
            true,
            async () => Text((await PageAsync(http, "/employees/SF001")).Html)
                .Contains("\u20A61,007,805.00"));
        await ExpectAsync("A casual worker's pay is a day rate",
            "\u20A66,500.00 a day",
            async () => Regex.Match(Text((await PageAsync(http,
                "/employees/CW001")).Html), "id=\"pay\">([^(]*) \\(")
                .Groups[1].Value);
        await ExpectAsync("No such person: 404 with the friendly page",
            "404 True",
            async () =>
            {
                (int status, string html) = await PageAsync(http,
                    "/employees/SF999");
                return $"{status} {html.Contains("Page not found")}";
            });
        await ExpectAsync("sf001 (lower case): 404", 404,
            async () => (await PageAsync(http, "/employees/sf001")).Status);
        await ExpectAsync("SF01 (too short): the route does not match, 404",
            404,
            async () => (await PageAsync(http, "/employees/SF01")).Status);
        await ExpectAsync("GET /runs/2027-03: 5 departments", "200 5",
            async () =>
            {
                (int status, string html) = await PageAsync(http,
                    "/runs/2027-03");
                return $"{status} {Rows(html)}";
            });
        await ExpectAsync("GET /runs/2027-13: 404", 404,
            async () => (await PageAsync(http, "/runs/2027-13")).Status);
    }

    // Every view of ours has @model: its base class is RazorPage<TModel>
    // with a real TModel, not dynamic (object)
    private static void StronglyTyped()
    {
        string[] views =
        [
            "Views_Home_Index", "Views_Employees_Index",
            "Views_Employees_Details", "Views_Runs_Index", "Views_Runs_Details",
        ];
        foreach (string view in views)
        {
            Expect($"{view.Replace('_', '/')[6..]}.cshtml is strongly typed",
                true,
                () => MvcCode.GetType($"AspNetCoreGeneratedDocument.{view}")
                    ?.BaseType is { IsGenericType: true } b
                    && b.GetGenericTypeDefinition() == typeof(RazorPage<>)
                    && b.GetGenericArguments()[0] != typeof(object));
        }
        Expect("RouteFor: another page with the same filters",
            "page=2 department=Sales q=ade",
            () => string.Join(' ', new EmployeeListViewModel
            {
                Page = new Page<EmployeeSummary>([], 1, 10, 0),
                Department = "Sales",
                Search = "ade",
                Departments = [],
            }.RouteFor(2).Select(kv => $"{kv.Key}={kv.Value}")));
        Expect("RouteFor: no filters, just the page", "page=3",
            () => string.Join(' ', new EmployeeListViewModel
            {
                Page = new Page<EmployeeSummary>([], 1, 10, 0),
                Departments = [],
            }.RouteFor(3).Select(kv => $"{kv.Key}={kv.Value}")));
        Expect("The list's view model is EmployeeListViewModel",
            "EmployeeListViewModel",
            () => MvcCode.GetType(
                "AspNetCoreGeneratedDocument.Views_Employees_Index")
                ?.BaseType?.GetGenericArguments()[0].Name);
    }

    private static async Task ViewsAsync(HttpClient http)
    {
        await ExpectAsync("Razor encodes what people type: <b> stays text",
            "True False",
            async () =>
            {
                string html = (await PageAsync(http,
                    "/employees?q=%3Cb%3Ex%3C%2Fb%3E")).Html;
                return $"{html.Contains("&lt;b&gt;x&lt;/b&gt;")} " +
                    $"{html.Contains("<b>x</b>")}";
            });
        await ExpectAsync("Money is shown in naira", true,
            async () => Text((await PageAsync(http, "/runs")).Html)
                .Contains("\u20A69,136,895.08"));
        await ExpectAsync("The home page shows the latest run", true,
            async () => (await PageAsync(http, "/")).Html
                .Contains("href=\"/runs/2027-03\""));
    }

    private static async Task LayoutAsync(HttpClient http)
    {
        await ExpectAsync("Each page's title comes from ViewData[\"Title\"]",
            "Amaka Obi - Sahel Fresh Foods payroll",
            async () => Regex.Match((await PageAsync(http, "/employees/SF001"))
                .Html, "<title>(.*?)</title>").Groups[1].Value);
        await ExpectAsync("The layout marks the current menu item",
            "Employees Pay runs",
            async () =>
            {
                string Active(string html) => Regex.Match(html,
                    "class=\"nav-link active\"[^>]*>([^<]*)<").Groups[1].Value;
                return $"{Active((await PageAsync(http, "/employees")).Html)} " +
                    $"{Active((await PageAsync(http, "/runs")).Html)}";
            });
        await ExpectAsync("No such URL: the friendly 404 page, in the layout",
            "404 True True",
            async () =>
            {
                (int status, string html) = await PageAsync(http, "/nothing");
                return $"{status} {html.Contains("Page not found")} " +
                    $"{html.Contains("navbar")}";
            });
        await ExpectAsync("Static files: Bootstrap's CSS is served", 200,
            async () =>
            {
                using HttpResponseMessage r = await http.GetAsync(
                    "/lib/bootstrap/dist/css/bootstrap.min.css");
                return (int)r.StatusCode;
            });
    }

    private static void MvcLayers()
    {
        Section("Week 9: the layers still hold");
        Expect("Payroll.Mvc never uses Payroll.Data, Storage or EF Core",
            "(none)",
            () => Problems(Uses(MvcCode).Where(n => IsEfCore(n) ||
                n is "Payroll.Data" or "Payroll.Storage")));
        Expect("Controllers ask only for Hosting services, options and " +
            "policies",
            "(none)",
            () => Problems(MvcCode.GetTypes()
                .Where(t => t.Name.EndsWith("Controller") && !t.IsAbstract)
                .SelectMany(t => t.GetConstructors())
                .SelectMany(c => c.GetParameters())
                .Select(p => p.ParameterType)
                .Where(t => t.Assembly != HostingCode
                    && t != typeof(IAuthorizationService)
                    && t != typeof(ILogger<CspReportsController>)   // Week 14
                    && !(t.IsGenericType &&
                    t.GetGenericTypeDefinition() == typeof(IOptions<>)))
                .Select(t => t.Name)));
        Expect("The directory port has its adapter, registered scoped",
            "Scoped",
            () =>
            {
                ServiceCollection services = new();
                services.AddLogging();
                services.AddPayroll(Settings("Server=nowhere"));
                return services.Last(d => d.ServiceType ==
                    typeof(IEmployeeDirectory)).Lifetime.ToString();
            });
    }

    // Earlier weeks: a check of your own for a page (MyPageCheckAsync)
    private static async Task MyPageCheckAsync(string connectionString)
    {
        WebApplication app = await StartMvcAsync(Settings(connectionString));
        try
        {
            using HttpClient http = new() { BaseAddress = new(Address(app)) };
            await ExpectAsync("MyPageCheck: HR has 2 people", 2,
                async () => Rows((await PageAsync(http,
                    "/employees?department=HR")).Html));
        }
        finally
        {
            await app.StopAsync();
            await app.DisposeAsync();
        }
    }

    // ---- helpers ----

    // The real MVC app (Payroll.Mvc), on a free port, in Production. With
    // no `adjust`, every request comes from someone who may do everything
    // (EveryRole); Week 11's checks sign in for real.
    private static async Task<WebApplication> StartMvcAsync(
        IConfiguration settings, Action<IServiceCollection>? adjust = null,
        LogCapture? logs = null)
    {
        // The content root is the project folder, where wwwroot is: in
        // Production the static files are read from there
        WebApplication app = PayrollMvc.Build(["--environment", "Production",
            "--contentRoot", ProjectFolder("Payroll.Mvc")],
            builder =>
            {
                builder.Configuration.AddConfiguration(settings);
                builder.WebHost.UseUrls("http://127.0.0.1:0");
                builder.Logging.ClearProviders();
                if (logs is not null)
                {
                    builder.Logging.AddProvider(logs);
                }
                (adjust ?? EveryRole.Use)(builder.Services);
            });
        await app.StartAsync();
        return app;
    }

    // src/<project>, found from wherever the checks are run
    private static string ProjectFolder(string project) =>
        Path.Combine(Path.GetDirectoryName(SamplesFolder())!, "..", project);

    // A page as a browser gets it: the status code and the HTML
    private static async Task<(int Status, string Html)> PageAsync(
        HttpClient http, string url)
    {
        using HttpResponseMessage r = await http.GetAsync(url);
        return ((int)r.StatusCode, await r.Content.ReadAsStringAsync());
    }

    // The page as a person reads it. Razor writes characters outside plain
    // ASCII as codes: the naira sign arrives as &#x20A6;
    private static string Text(string html) => WebUtility.HtmlDecode(html);

    // Rows in the page's table body (0 when there is no table)
    private static int Rows(string html)
    {
        Match body = Regex.Match(html, "<tbody>(.*?)</tbody>",
            RegexOptions.Singleline);
        return body.Success
            ? Regex.Matches(body.Groups[1].Value, "<tr").Count
            : 0;
    }

    // The "20 employees in Warehouse" line, as one line of text
    private static string CountLine(string html) => WebUtility.HtmlDecode(
        Regex.Replace(Regex.Match(html, "id=\"count\">(.*?)</p>",
            RegexOptions.Singleline).Groups[1].Value, "\\s+", " ").Trim());
}
