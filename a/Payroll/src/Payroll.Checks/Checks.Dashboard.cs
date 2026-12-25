using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Payroll.Domain;
using Payroll.Hosting;
using Payroll.Mvc.Models;

namespace Payroll.Checks;

// Known answers for Week 12 Track A: the admin layout, the dashboard, the
// table's JSON and the pieces of pages that scripts ask for. The checks do
// not run JavaScript: they ask what a script would ask, and only LOOK at the
// script files. "Try it" in the booklet is for the rest.
public static partial class Checks
{
    private static async Task Week12Async(string connectionString)
    {
        Section("Week 12: the dashboard's arithmetic");
        DashboardModel();
        WebApplication app = await StartMvcAsync(Settings(connectionString),
            _ => { });
        try
        {
            using Browser hr = new(Address(app));
            using Browser pay = new(Address(app));
            await hr.SignInAsync("check.hr");
            await pay.SignInAsync("check.pay");
            Section("Week 12: the admin layout and the dashboard");
            await AdminLayoutAsync(hr);
            await DashboardPageAsync(hr, pay);
            Section("Week 12: the table asks the server");
            // 21 people: the 20 of the samples, and one Week 10's checks added
            TableRequests();
            await SortingAsync(connectionString);
            await RowsAsync(Address(app), hr);
            await TablePageAsync(hr);
            Section("Week 12: pieces of pages (AJAX)");
            await MonthPieceAsync(pay);
            await EditPieceAsync(hr, pay);
        }
        finally
        {
            await app.StopAsync();
            await app.DisposeAsync();
        }
        Section("Week 12: your own check");
        await MyDashboardCheckAsync(connectionString);
    }

    // ---- the view model: no database, no page ----

    private static void DashboardModel()
    {
        MonthTotals feb = new("2027-02", 15, 0, 0, 0, 0, 200_000m, 250_000m);
        MonthTotals mar = new("2027-03", 16, 0, 0, 0, 0, 210_000m, 240_000m);
        List<DepartmentCost> costs =
        [
            new("Sales", 10, 0, 0, 160_000m), new("HR", 6, 0, 0, 80_000m),
        ];
        DashboardViewModel Model(MonthTotals? before) =>
            DashboardViewModel.From(new MonthDashboard(["2027-02", "2027-03"],
                mar, before, costs, []));

        Expect("Change: up 5.0%, down 4.0%, and none",
            "+5.0% on last month | -4.0% on last month | 0.0% on last month",
            () => string.Join(" | ", DashboardViewModel.Change(210, 200),
                DashboardViewModel.Change(240, 250),
                DashboardViewModel.Change(7, 7)));
        Expect("Change: nothing before, nothing to say", "null null",
            () => $"{DashboardViewModel.Change(5, null) ?? "null"} " +
                $"{DashboardViewModel.Change(5, 0) ?? "null"}");
        Expect("Share: 66.7 and 33.3; of nothing, 0", "66.7 33.3 0",
            () => string.Join(' ',
                DashboardViewModel.Share(160_000, 240_000),
                DashboardViewModel.Share(80_000, 240_000),
                DashboardViewModel.Share(5, 0)));
        Expect("Four cards: people, net, PAYE, employer cost",
            "16 ₦210,000.00 ₦0.00 ₦240,000.00",
            () => string.Join(' ', Model(feb).Cards.Select(c => c.Value)));
        Expect("The first month compares with nothing", true,
            () => Model(null).Cards.Count == 4 &&
                Model(null).Cards.All(c => c.Change is null));
        Expect("A bar for each department, with its share",
            "Sales 66.7, HR 33.3",
            () => string.Join(", ", Model(feb).Bars
                .Select(b => $"{b.Department} {b.PercentText}")));
    }

    // ---- Tuesday: the layout and the page ----

    private static async Task AdminLayoutAsync(Browser hr)
    {
        string html = Markup((await hr.GetAsync("/employees")).Html);
        Expect("The menu is a column from 992 px on (offcanvas-lg)", true,
            () => Regex.IsMatch(html,
                "<aside[^>]*class=\"[^\"]*\\boffcanvas-lg\\b[^>]*id=\"menu\"",
                RegexOptions.Singleline));
        Expect("...and below that a button opens it", true,
            () => Regex.IsMatch(html, "<button[^>]*\\bd-lg-none\\b[^>]*" +
                "data-bs-toggle=\"offcanvas\"[^>]*data-bs-target=\"#menu\"",
                RegexOptions.Singleline));
        Expect("The button has a name for a screen reader", true,
            () => Regex.IsMatch(html, "<button[^>]*data-bs-target=\"#menu\"" +
                "[^>]*aria-label=\"[^\"]+\"", RegexOptions.Singleline));
    }

    private static async Task DashboardPageAsync(Browser hr, Browser pay)
    {
        (int status, string html, _) = await pay.GetAsync("/dashboard");
        html = Markup(html);
        Expect("GET /dashboard: the latest paid month", "200 2027-03",
            () => $"{status} {MonthTitle(html)}");
        Expect("Four cards, with real figures", "4 True True",
            () => $"{Regex.Matches(html, "class=\"card-body\"").Count} " +
                $"{Text(html).Contains("₦9,136,895.08")} " +
                $"{Text(html).Contains("-4.8% on last month")}");
        await ExpectAsync("?month=2027-01 shows January, and keeps it chosen",
            "2027-01 True",
            async () =>
            {
                string page = (await pay.GetAsync("/dashboard?month=2027-01"))
                    .Html;
                return $"{MonthTitle(page)} " + Regex.IsMatch(page,
                    "<option selected=\"selected\">2027-01");
            });
        await ExpectAsync("A month not paid, and no month at all: 404",
            "404 404",
            async () =>
                $"{(await pay.GetAsync("/dashboard?month=2027-09")).Status} " +
                $"{(await pay.GetAsync("/dashboard?month=soon")).Status}");
        await ExpectAsync("Payroll's menu has the dashboard; HR may not open " +
            "it",
            "True False /account/denied",
            async () =>
            {
                const string link = "href=\"/dashboard\"";
                string? to = (await hr.GetAsync("/dashboard")).Location;
                return $"{(await pay.GetAsync("/")).Html.Contains(link)} " +
                    $"{(await hr.GetAsync("/")).Html.Contains(link)} " +
                    Regex.Match(to ?? "", "/account/denied");
            });
        // Week 14 draws them with <progress>; before that, two <div>s
        List<string> now = Regex.Matches(html,
            "<progress[^>]*\\bvalue=\"([0-9.]+)\"[^>]*>\\1%|" +
            "role=\"progressbar\"[^>]*aria-valuenow=\"([0-9.]+)\"[^>]*>" +
            "\\s*<div[^>]*style=\"width: \\2%\"", RegexOptions.Singleline)
            .Select(m => m.Groups[1].Value + m.Groups[2].Value).ToList();
        Expect("Five bars: the width and what a screen reader hears agree",
            "5 58.8", () => $"{now.Count} {now.FirstOrDefault()}");
        Expect("The bars add up to 100%", true,
            () => now.Count > 0 && Math.Abs(now.Sum(decimal.Parse) - 100)
                < 0.3m);
    }

    // ---- Wednesday: the table ----

    private static void TableRequests()
    {
        Expect("Rows 0, 10 and 45: pages 1, 2 and 2 (of 25)", "1 2 2",
            () => string.Join(' ',
                new DataTableRequest { Start = 0, Length = 10 }.Page,
                new DataTableRequest { Start = 10, Length = 10 }.Page,
                new DataTableRequest { Start = 45, Length = 25 }.Page));
        Expect("length=-1 (all) and start=-10 make no page", "0 0",
            () => string.Join(' ',
                new DataTableRequest { Start = 0, Length = -1 }.Page,
                new DataTableRequest { Start = -10, Length = 10 }.Page));
        Expect("Columns we know, by name; anything else is Name",
            "StaffId Department HireDate Name Name",
            () => string.Join(' ', new[] { "staffId", "department",
                "hireDate", "AnnualRent; DROP TABLE Employees", null }
                .Select(n => new DataTableRequest
                {
                    Order = [new DataTableOrder { Name = n }],
                }.SortBy)));
        Expect("dir=desc is descending", "True False",
            () => string.Join(' ', new[] { "desc", "asc" }
                .Select(d => new DataTableRequest
                {
                    Order = [new DataTableOrder { Dir = d }],
                }.Descending)));
    }

    private static async Task SortingAsync(string connectionString)
    {
        ServiceCollection services = new();
        services.AddLogging();
        services.AddPayroll(Settings(connectionString));
        await using ServiceProvider provider = Provider(services, false);
        async Task<List<EmployeeSummary>> Page(EmployeeSort sort,
            bool descending, int page = 1, int size = 50)
        {
            await using AsyncServiceScope scope = provider.CreateAsyncScope();
            return (await scope.ServiceProvider
                .GetRequiredService<EmployeeService>().SearchAsync(null, null,
                    page, size, sort, descending)).Value.Items;
        }

        await ExpectAsync("Newest first: hire dates only go down", true,
            async () =>
            {
                List<DateOnly> dates = (await Page(EmployeeSort.HireDate, true))
                    .Select(e => e.HireDate).ToList();
                return dates.SequenceEqual(dates.OrderDescending());
            });
        await ExpectAsync("By staff id, both ways", "CW001 True",
            async () =>
            {
                List<string> up = (await Page(EmployeeSort.StaffId, false))
                    .Select(e => e.StaffId).ToList();
                List<string> down = (await Page(EmployeeSort.StaffId, true))
                    .Select(e => e.StaffId).ToList();
                down.Reverse();
                return $"{up[0]} {up.SequenceEqual(down)}";
            });
        await ExpectAsync("By department, 3 a page: nobody twice, nobody lost",
            true,
            async () =>
            {
                List<EmployeeSummary> all = [];
                for (int page = 1; page <= 7; page++)
                {
                    all.AddRange(await Page(EmployeeSort.Department, false,
                        page, 3));
                }
                List<string> order = all.Select(e => e.Department).ToList();
                return all.Select(e => e.StaffId).Distinct().Count() == 21
                    && order.SequenceEqual(order.Order());
            });
    }

    private static async Task RowsAsync(string address, Browser hr)
    {
        const string rows = "/employees/rows?draw=7&start=0&length=10";
        async Task<JsonElement> Ask(string more)
        {
            (_, string json, _) = await hr.ScriptAsync(rows + more);
            return JsonDocument.Parse(json).RootElement;
        }

        await ExpectAsync("Rows: draw comes back, 21 in all, 10 rows",
            "7 21 21 10",
            async () =>
            {
                JsonElement a = await Ask("");
                return $"{a.GetProperty("draw")} " +
                    $"{a.GetProperty("recordsTotal")} " +
                    $"{a.GetProperty("recordsFiltered")} " +
                    $"{a.GetProperty("data").GetArrayLength()}";
            });
        await ExpectAsync("search[value]=ade: 3 of 21", "21 3",
            async () =>
            {
                JsonElement a = await Ask("&search%5Bvalue%5D=ade");
                return $"{a.GetProperty("recordsTotal")} " +
                    $"{a.GetProperty("recordsFiltered")}";
            });
        await ExpectAsync("order[0]: staff ids from the end", true,
            async () =>
            {
                string[] ids = [.. (await Ask("&order%5B0%5D%5Bname%5D=staffId" +
                    "&order%5B0%5D%5Bdir%5D=desc")).GetProperty("data")
                    .EnumerateArray().Select(r => r.GetProperty("staffId")
                    .GetString()!)];
                return ids[0].StartsWith("SF")
                    && ids.SequenceEqual(ids.OrderDescending());
            });
        await ExpectAsync("The department filter is one more value", 7,
            async () => (await Ask("&department=Warehouse"))
                .GetProperty("recordsFiltered").GetInt32());
        await ExpectAsync("length=-1 and length=5000: 400, not everybody",
            "400 400",
            async () => string.Join(' ',
                (await hr.ScriptAsync("/employees/rows?draw=1&length=-1"))
                    .Status,
                (await hr.ScriptAsync("/employees/rows?draw=1&length=5000"))
                    .Status));
        await ExpectAsync("A script without a session: 401, not the sign-in " +
            "page; an Employee: 403", "401 403",
            async () =>
            {
                using Browser nobody = new(address);
                using Browser self = new(address);
                await self.SignInAsync("check.self");
                return $"{(await nobody.ScriptAsync(rows)).Status} " +
                    $"{(await self.ScriptAsync(rows)).Status}";
            });
    }

    private static async Task TablePageAsync(Browser hr)
    {
        string html = Markup((await hr.GetAsync("/employees")).Html);
        Expect("The list loads DataTables and employees.js", "True True True",
            () => string.Join(' ',
                html.Contains("/lib/datatables/js/dataTables.min.js"),
                html.Contains("/lib/datatables/js/dataTables.bootstrap5"),
                Regex.IsMatch(html,
                    "<script type=\"module\" src=\"/js/employees")));
        string js = await ScriptAsync(hr, "employees.js");
        Expect("employees.js: the server does the paging", "True True",
            () => $"{js.Contains("serverSide: true")} " +
                js.Contains("/employees/rows"));
        Expect("employees.js: every column has a renderer (no raw HTML)",
            true,
            () => Regex.Matches(js, "\\bdata: '").Count is var columns
                && columns >= 6
                && Regex.Matches(js, "\\brender\\b *(:|,|\\()").Count
                    >= columns
                && js.Contains("DataTable.render.text()"));
    }

    // ---- Friday: pieces of pages ----

    private static async Task MonthPieceAsync(Browser pay)
    {
        (int status, string html, _) =
            await pay.ScriptAsync("/dashboard/month/2027-02");
        Expect("/dashboard/month/2027-02: a piece, without the layout",
            "200 2027-02 False",
            () => $"{status} {MonthTitle(html)} {html.Contains("<html")}");
        Expect("...with February's 4 cards, 5 bars and 15 payslips",
            "4 5 15",
            () => $"{Regex.Matches(html, "class=\"card-body\"").Count} " +
                $"{Regex.Matches(html, "role=\"progressbar\"|<progress").Count} " +
                $"{Rows(html)}");
        await ExpectAsync("...and 404 for a month that was not paid", 404,
            async () => (await pay.ScriptAsync("/dashboard/month/2027-09"))
                .Status);
        string js = await ScriptAsync(pay, "dashboard.js");
        Expect("dashboard.js: fetches the piece, stops the older question",
            "True True True",
            () => string.Join(' ', js.Contains("getHtml("),
                js.Contains("AbortController"), js.Contains(".abort()")));
        string fetch = await ScriptAsync(pay, "payroll-fetch.js");
        Expect("payroll-fetch.js: says it is a script, looks at the status",
            "True True True",
            () => string.Join(' ', fetch.Contains("X-Requested-With"),
                fetch.Contains("401"), fetch.Contains("response.ok")));
    }

    private static async Task EditPieceAsync(Browser hr, Browser pay)
    {
        const string url = "/employees/SF007/edit-form";
        (_, string form, _) = await hr.ScriptAsync(url);
        string Field(string name) => Text(Regex.Match(form,
            $"<input[^>]*id=\"{name}\"[^>]*value=\"([^\"]*)\"",
            RegexOptions.Singleline).Groups[1].Value);
        string rent = Field("AnnualRent");
        string name = Field("Name");
        string department = Text(Regex.Match(form,
            "<option selected=\"selected\"[^>]*>([^<]+)").Groups[1].Value);
        Task<(int Status, string Html, string? Location)> Save(
            string newName, bool token = true) => hr.PostAsync(url,
            [("Name", newName), ("Department", department),
                ("AnnualRent", rent)], token);

        Expect("The edit form as a piece: no layout, with its token",
            "False True",
            () => $"{form.Contains("<html")} " +
                form.Contains("__RequestVerificationToken"));
        await ExpectAsync("Saved: 204, nothing to show - and it is saved",
            "204 True",
            async () =>
            {
                int status = (await Save("Ada Test")).Status;
                bool there = (await hr.GetAsync("/employees/SF007")).Html
                    .Contains("Ada Test");
                await Save(name);
                return $"{status} {there}";
            });
        await ExpectAsync("Not valid: 422, and the form again with a message",
            "422 False True",
            async () =>
            {
                (int status, string again, _) = await Save("");
                return $"{status} {again.Contains("<html")} " +
                    again.Contains("The Name field is required");
            });
        await ExpectAsync("Without the token: 400. Payroll: 403", "400 403",
            async () => $"{(await Save(name, token: false)).Status} " +
                $"{(await pay.ScriptAsync(url)).Status}");
    }

    // Earlier weeks: a check of your own for this week's pages
    private static async Task MyDashboardCheckAsync(string connectionString)
    {
        WebApplication app = await StartMvcAsync(Settings(connectionString));
        try
        {
            using HttpClient http = new() { BaseAddress = new(Address(app)) };
            await ExpectAsync("MyDashboardCheck: the page and the piece show " +
                "the same figures", true,
                async () =>
                {
                    static string Cards(string html) => Regex.Match(html,
                        "id=\"cards\">(.*?)id=\"bars\"",
                        RegexOptions.Singleline).Groups[1].Value;
                    string page = (await PageAsync(http,
                        "/dashboard?month=2027-02")).Html;
                    string piece = (await PageAsync(http,
                        "/dashboard/month/2027-02")).Html;
                    return Cards(page).Length > 0
                        && Cards(page) == Cards(piece);
                });
        }
        finally
        {
            await app.StopAsync();
            await app.DisposeAsync();
        }
    }

    // ---- helpers ----

    private static string MonthTitle(string html) => Regex.Match(html,
        "id=\"month-title\">([^<]*)<").Groups[1].Value;

    // Without HTML comments: a commented-out answer is no answer
    private static string Markup(string html) => Regex.Replace(html,
        "<!--.*?-->", "", RegexOptions.Singleline);

    // One of our script files, without its comments
    private static async Task<string> ScriptAsync(Browser b, string file) =>
        Regex.Replace((await b.GetAsync($"/js/{file}")).Html,
            "/\\*.*?\\*/|(?<![:'\"])//[^\n]*", "", RegexOptions.Singleline);
}
