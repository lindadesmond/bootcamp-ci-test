using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Payroll.Domain;
using Payroll.Hosting;
using Payroll.Mvc.Security;

namespace Payroll.Checks;

// Known answers for Week 14 Track A: faster (measured, one query, kept in
// memory) and safer (headers, content policy, cross-site scripting and
// forged requests). The checks count queries, not milliseconds: a count is
// the same on every computer.
public static partial class Checks
{
    private static async Task Week14Async(string connectionString)
    {
        LogCapture logs = new();
        WebApplication app = await StartMvcAsync(Settings(connectionString,
            ("Security:Csp", "Enforce")), _ => { }, logs);
        try
        {
            using Browser hr = new(Address(app));
            using Browser pay = new(Address(app));
            await hr.SignInAsync("check.hr");
            await pay.SignInAsync("check.pay");

            Section("Week 14: measure, then ask the database less");
            await TimingAsync(pay, logs);
            await AnnualTaxAsync(connectionString, hr, pay, logs);
            await CancellingAsync(connectionString);
            await FiguresAsync(connectionString);
            await FiguresOnPagesAsync(hr, pay, logs);

            Section("Week 14: what the browser may do");
            await HeadersAsync(connectionString, Address(app), hr);
            await ReportsAsync(Address(app), logs);
            await NoInlineAsync(hr, pay);

            Section("Week 14: other people's text, other people's requests");
            await ScriptInTextAsync(hr);
            await RefreshAsync(Address(app), hr, pay);
        }
        finally
        {
            await app.StopAsync();
            await app.DisposeAsync();
        }
        Section("Week 14: your own check");
        await MyTicketCheckAsync(connectionString);
    }

    // ---- Monday: faster ----

    // The queries of the last request for this page, from the log
    private static string Queries(LogCapture logs, string page)
    {
        LogRecord? last = logs.Records.LastOrDefault(r => r.EventId == 210
            && r.Values["Page"]?.ToString() == page);
        return last is null ? "not in the log"
            : last.Values["Queries"]?.ToString() ?? "";
    }

    private static async Task TimingAsync(Browser pay, LogCapture logs)
    {
        await pay.GetAsync("/employees?search=Amaka");
        LogRecord? line = logs.Records.LastOrDefault(r => r.EventId == 210);
        Expect("Each page is timed: method, page, status, queries",
            "GET Employees.Index 200 True",
            () => line is null ? "not in the log"
                : $"{line.Values["Method"]} {line.Values["Page"]} " +
                    $"{line.Values["StatusCode"]} " +
                    $"{line.Values["Queries"] is int and > 1}");
        Expect("What somebody searched for is not in the log", false,
            () => line is null || line.Text.Contains("Amaka"));
    }

    private static async Task AnnualTaxAsync(string connectionString,
        Browser hr, Browser pay, LogCapture logs)
    {
        const string url = "/reports/annual-tax/2027";
        List<AnnualTaxLine> lines = await AskAsync<IAnnualTax,
            List<AnnualTaxLine>>(Settings(connectionString), a =>
            a.ForYearAsync(2027));
        Expect("Annual tax: the year adds up to the paid months' totals",
            true,
            () =>
            {
                List<MonthTotals> months = AskAsync<IPayRunStore,
                    List<MonthTotals>>(Settings(connectionString),
                    r => r.MonthTotalsAsync()).GetAwaiter().GetResult();
                return lines.Sum(l => l.Gross) == months.Sum(m => m.Gross)
                    && lines.Sum(l => l.Paye) == months.Sum(m => m.Paye);
            });
        Expect("...in staff id order, Amaka with 3 months and ₦137,445.00",
            "True 3 137445.00",
            () =>
            {
                AnnualTaxLine amaka = lines.Single(l => l.StaffId == "SF001");
                return $"{lines.Select(l => l.StaffId).SequenceEqual(lines
                    .Select(l => l.StaffId).Order())} {amaka.Months} " +
                    $"{amaka.Paye:0.00}";
            });
        (int status, _, _) = await pay.GetAsync(url);
        Expect("The page asks the database ONCE, not once a person", "200 1",
            () => $"{status} {Queries(logs, "Reports.AnnualTax")}");
        await ExpectAsync("A year without pay runs: 404. HR: refused",
            "404 True",
            async () =>
                $"{(await pay.GetAsync("/reports/annual-tax/2031")).Status} " +
                ((await hr.GetAsync(url)).Location ?? "")
                    .Contains("/account/denied"));
    }

    private static async Task CancellingAsync(string connectionString)
    {
        await ExpectAsync("Nobody is waiting: the search and the year stop",
            "stopped stopped",
            async () =>
            {
                CancellationToken gone = new(canceled: true);
                async Task<string> Stops(Func<Task> work)
                {
                    try
                    {
                        await work();
                        return "went on";
                    }
                    catch (OperationCanceledException)
                    {
                        return "stopped";
                    }
                }

                IConfiguration settings = Settings(connectionString);
                return await Stops(() => AskAsync<EmployeeService, bool>(
                        settings, async s => (await s.SearchAsync(
                            null, "a", cancellationToken: gone)).IsSuccess))
                    + " " + await Stops(() => AskAsync<IAnnualTax, int>(
                        settings, async a =>
                            (await a.ForYearAsync(2027, gone)).Count));
            });
    }

    private static async Task FiguresAsync(string connectionString)
    {
        ServiceCollection services = new();
        services.AddLogging();
        services.AddPayroll(Settings(connectionString));
        await using ServiceProvider provider = Provider(services, false);

        // One request: a scope of its own, and how often it asked
        async Task<int> Ask(Func<IPayrollFigures, Task> question)
        {
            await using AsyncServiceScope scope = provider.CreateAsyncScope();
            await question(scope.ServiceProvider
                .GetRequiredService<IPayrollFigures>());
            return scope.ServiceProvider.GetRequiredService<IQueryCounter>()
                .Count;
        }

        PayPeriod march = new(2027, 3);
        await ExpectAsync("The months: asked once, then remembered", "1 0",
            async () => $"{await Ask(f => f.MonthsAsync())} " +
                await Ask(f => f.MonthsAsync()));
        await ExpectAsync("The costs of March: the same", "1 0",
            async () => $"{await Ask(f => f.CostsAsync(march))} " +
                await Ask(f => f.CostsAsync(march)));
        await ExpectAsync("The departments and the head count too", "True 0",
            async () =>
            {
                int first = await Ask(f => f.DepartmentsAsync())
                    + await Ask(f => f.EmployeeCountAsync());
                return $"{first is 2 or 3} " +
                    (await Ask(f => f.DepartmentsAsync())
                    + await Ask(f => f.EmployeeCountAsync()));
            });
        await ExpectAsync("A month not paid: null, and no key in the cache",
            "True True",
            async () =>
            {
                MemoryCache cache = (MemoryCache)provider
                    .GetRequiredService<IMemoryCache>();
                int before = cache.Count;
                bool none = true;
                await Ask(async f => none =
                    await f.CostsAsync(new PayPeriod(2028, 1)) is null);
                return $"{none} {before > 0 && cache.Count == before}";
            });
        await ExpectAsync("ForgetRuns: months and costs are asked for again; " +
            "the departments are not", "1 1 0",
            async () =>
            {
                await Ask(f =>
                {
                    f.ForgetRuns();
                    return Task.CompletedTask;
                });
                return $"{await Ask(f => f.MonthsAsync())} " +
                    $"{await Ask(f => f.CostsAsync(march))} " +
                    await Ask(f => f.DepartmentsAsync());
            });
        await KeepForAsync(connectionString);
        await PayingForgetsAsync(connectionString);
    }

    // A clock we can turn: MemoryCache takes one in its options
    private sealed class Clock : Microsoft.Extensions.Internal.ISystemClock
    {
        public DateTimeOffset UtcNow { get; set; } =
            new(2027, 4, 12, 9, 30, 0, TimeSpan.Zero);
    }

    private static Task KeepForAsync(string connectionString) =>
        ExpectAsync("After 4 minutes still remembered, after 6 not", "0 1",
            async () =>
            {
                Clock clock = new();
                ServiceCollection services = new();
                services.AddLogging();
                services.AddPayroll(Settings(connectionString));
                services.Replace(ServiceDescriptor.Singleton<IMemoryCache>(
                    new MemoryCache(new MemoryCacheOptions { Clock = clock })));
                await using ServiceProvider provider =
                    Provider(services, false);
                async Task<int> Months()
                {
                    await using AsyncServiceScope scope =
                        provider.CreateAsyncScope();
                    await scope.ServiceProvider
                        .GetRequiredService<IPayrollFigures>().MonthsAsync();
                    return scope.ServiceProvider
                        .GetRequiredService<IQueryCounter>().Count;
                }

                await Months();
                // Used in between: that must not make it live longer
                clock.UtcNow += TimeSpan.FromMinutes(4);
                int four = await Months();
                clock.UtcNow += TimeSpan.FromMinutes(2);
                return $"{four} {await Months()}";
            });

    // The services with ports of our own: nothing is written to the database
    private static async Task PayingForgetsAsync(string connectionString)
    {
        async Task<string> Told(Func<IServiceProvider, Task> work)
        {
            ForgetSpy spy = new();
            ServiceCollection services = new();
            services.AddLogging();
            services.AddPayroll(Settings(connectionString));
            services.Replace(ServiceDescriptor
                .Scoped<IPayrollFigures>(_ => spy));
            services.Replace(ServiceDescriptor
                .Scoped<IPayRunStore>(_ => spy));
            services.Replace(ServiceDescriptor
                .Scoped<IEmployeeRegistry>(_ => spy));
            await using ServiceProvider provider = Provider(services, false);
            await using AsyncServiceScope scope = provider.CreateAsyncScope();
            await work(scope.ServiceProvider);
            return string.Join(' ', spy.Told);
        }

        await ExpectAsync("A month is paid: saved first, then forgotten",
            "saved runs",
            () => Told(s => s.GetRequiredService<PayrollService>()
                .PayAsync(new PayPeriod(2027, 3), new SilentReport())));
        await ExpectAsync("An employee is added: the same with the staff",
            "added staff",
            () => Told(s => s.GetRequiredService<EmployeeService>()
                .AddAsync(new NewEmployee("SF098", "Check Person", "Sales",
                    "Salaried", new DateOnly(2027, 5, 1), 0m,
                    new SalaryDetails(new DateOnly(2027, 5, 1), 100_000m,
                        0m, 0m, 0m, false), null))));
    }

    private static async Task FiguresOnPagesAsync(Browser hr, Browser pay,
        LogCapture logs)
    {
        async Task<string> Twice(Browser who, string url, string page)
        {
            await who.GetAsync(url);
            await who.GetAsync(url);
            return Queries(logs, page);
        }

        await ExpectAsync("The second time: home 0 queries, pay runs 0",
            "0 0", async () => $"{await Twice(pay, "/", "Home.Index")} " +
                await Twice(pay, "/runs", "Runs.Index"));
        await ExpectAsync("...the dashboard 1: payslips are never kept", "1",
            () => Twice(pay, "/dashboard", "Dashboard.Index"));
        await ExpectAsync("...and the rows of the table 2, not 3", "2",
            async () =>
            {
                await hr.ScriptAsync("/employees/rows?draw=1&length=10");
                await hr.ScriptAsync("/employees/rows?draw=2&length=10");
                return Queries(logs, "Employees.Rows");
            });
    }

    // ---- Wednesday: safer ----

    private static async Task HeadersAsync(string connectionString,
        string address, Browser hr)
    {
        using HttpClient http = new() { BaseAddress = new(address) };
        async Task<string> Header(string url, string name)
        {
            using HttpResponseMessage r = await http.GetAsync(url);
            return r.Headers.TryGetValues(name, out var v)
                ? string.Join(",", v) : "(none)";
        }

        const string csp = "Content-Security-Policy";
        string policy = await Header("/account/sign-in", csp);
        Expect("The policy: only our own files, no frames, forms to us",
            "(none)",
            () => Problems(new[]
            {
                "default-src 'self'", "object-src 'none'", "base-uri 'none'",
                "form-action 'self'", "frame-ancestors 'none'",
                "report-uri /csp-reports",
            }.Where(d => !policy.Split("; ").Contains(d))));
        Expect("...and nothing that opens it again", false,
            () => policy == "(none)" || policy.Contains("unsafe")
                || policy.Contains('*'));
        await ExpectAsync("nosniff, and the referrer policy", "nosniff " +
            "strict-origin-when-cross-origin",
            async () => await Header("/account/sign-in",
                "X-Content-Type-Options") + " " +
                await Header("/account/sign-in", "Referrer-Policy"));
        await ExpectAsync("An error page (404) has the policy too", policy,
            () => Header("/Home/Status/404", csp));
        await ExpectAsync("Answers for a signed-in person are not kept by " +
            "the browser; a style sheet is", "True True",
            async () => $"{(await hr.CacheControlAsync(
                "/employees/rows?draw=1&length=10")).Contains("no-store")} " +
                !(await hr.CacheControlAsync("/css/site.css"))
                    .Contains("no-store"));
        await ExpectAsync("Security:Csp = ReportOnly: the other header",
            "(none) True",
            async () =>
            {
                WebApplication app = await StartMvcAsync(
                    Settings(connectionString, ("Security:Csp", "ReportOnly")),
                    _ => { });
                try
                {
                    using HttpResponseMessage r = await http.GetAsync(
                        Address(app) + "/account/sign-in");
                    string enforced = r.Headers.Contains(csp)
                        ? "there" : "(none)";
                    return $"{enforced} " +
                        r.Headers.Contains(csp + "-Report-Only");
                }
                finally
                {
                    await app.StopAsync();
                    await app.DisposeAsync();
                }
            });
        Expect("appsettings.json enforces it", "Enforce",
            () =>
            {
                using JsonDocument json = JsonDocument.Parse(File.ReadAllText(
                    Path.Combine(ProjectFolder("Payroll.Mvc"),
                        "appsettings.json")));
                return json.RootElement.GetProperty("Security")
                    .GetProperty("Csp").GetString();
            });
    }

    private static async Task ReportsAsync(string address, LogCapture logs)
    {
        using HttpClient http = new() { BaseAddress = new(address) };
        async Task<int> Send(string body)
        {
            using StringContent content = new(body, Encoding.UTF8,
                "application/csp-report");
            using HttpResponseMessage r =
                await http.PostAsync("/csp-reports", content);
            return (int)r.StatusCode;
        }

        string Last() => logs.Records.LastOrDefault(r => r.EventId == 211)
            ?.Message ?? "not in the log";

        await ExpectAsync("A browser's report is one line in the log",
            "204 /employees breaks the content policy: script-src-attr, " +
            "inline",
            async () =>
            {
                int status = await Send("""
                    {"csp-report":{"document-uri":
                    "http://localhost:5209/employees?search=Amaka",
                    "effective-directive":"script-src-attr",
                    "violated-directive":"script-src-attr",
                    "blocked-uri":"inline"}}
                    """);
                return $"{status} {Last()}";
            });
        await ExpectAsync("A report cannot fake a second line, or be long",
            "204 False True",
            async () =>
            {
                int status = await Send(JsonSerializer.Serialize(
                    new Dictionary<string, object>
                    {
                        ["csp-report"] = new Dictionary<string, string>
                        {
                            ["effective-directive"] =
                                "img-src\ninfo: Account 1 signed in",
                            ["blocked-uri"] = "https://bad.example.com/" +
                                new string('x', 2000),
                            ["document-uri"] = "http://localhost/runs",
                        },
                    }));
                return $"{status} {Last().Contains('\n')} " +
                    $"{Last().Length < 200}";
            });
        await ExpectAsync("Not a report: 400. Far too big: 413",
            "400 400 413",
            async () => $"{await Send("hello")} {await Send("[1]")} " +
                await Send("{\"a\":\"" + new string('x', 9000) + "\"}"));
    }

    private static async Task NoInlineAsync(Browser hr, Browser pay)
    {
        List<string> found = [];
        foreach ((Browser who, string url) in new[]
        {
            (hr, "/"), (hr, "/employees"), (hr, "/employees/SF001"),
            (hr, "/employees/new"), (hr, "/employees/SF001/documents"),
            (pay, "/dashboard"), (pay, "/runs"), (pay, "/runs/2027-03"),
            (pay, "/reports/annual-tax/2027"),
        })
        {
            (int status, string html, _) = await who.GetAsync(url);
            html = Markup(html);
            if (status != 200)
            {
                found.Add($"{url} answers {status}");
            }
            if (Regex.IsMatch(html, "<[^>]*\\sstyle=\"")
                || html.Contains("<style"))
            {
                found.Add($"{url} has a style");
            }
            if (Regex.IsMatch(html, "<[^>]*\\son[a-z]+=\"")
                || Regex.IsMatch(html, "<script(?![^>]*\\ssrc=)"))
            {
                found.Add($"{url} has a script");
            }
        }
        Expect("No page has a script or a style written into it", "(none)",
            () => Problems(found));
    }

    private static async Task ScriptInTextAsync(Browser hr)
    {
        const string url = "/employees/SF001/documents";
        const string name = "<img src=x onerror=alert(1)>.pdf";
        await ExpectAsync("The message after an upload shows a name with " +
            "HTML in it as text", "302 False True",
            async () =>
            {
                int status = (await hr.UploadAsync(url, "Other", name,
                    SmallPdf)).Status;
                string html = (await hr.GetAsync(url)).Html;
                // The page is as it was: delete the document again
                string id = Regex.Match(html, "/documents/(\\d+)/delete")
                    .Groups[1].Value;
                await hr.PostAsync($"{url}/{id}/delete", [], tokenFrom: url);
                return $"{status} {html.Contains("<img src=x")} " +
                    html.Contains("id=\"message\"");
            });
        string js = await ScriptAsync(hr, "edit-dialog.js");
        Expect("edit-dialog.js: a message goes in as textContent", true,
            () => Regex.IsMatch(js,
                "function message\\(text\\) \\{[^}]*\\.textContent = "));
    }

    private static async Task RefreshAsync(string address, Browser hr,
        Browser pay)
    {
        const string url = "/dashboard/refresh";
        string token = Regex.Match((await pay.GetAsync("/dashboard")).Html,
            "name=\"__RequestVerificationToken\" type=\"hidden\" " +
            "value=\"([^\"]+)\"").Groups[1].Value;
        await ExpectAsync("Refresh from a script: the token in a header, 204",
            204, () => pay.PostScriptAsync(url, token));
        await ExpectAsync("...without the token: 400", 400,
            () => pay.PostScriptAsync(url, null));
        await ExpectAsync("A form with a bad token: 400, WITH a page that " +
            "says so", "400 True",
            async () =>
            {
                (int status, string html) =
                    await pay.PostWithTokenAsync(url, "not-a-token");
                return $"{status} {html.Contains("<h1")}";
            });
        await ExpectAsync("...as a link (GET): nothing there. HR: refused",
            "404 True",
            async () => $"{(await pay.GetAsync(url)).Status} " +
                ((await hr.PostAsync(url, [], tokenFrom: "/")).Location ?? "")
                    .Contains("/account/denied"));
        string js = await ScriptAsync(pay, "payroll-fetch.js");
        Expect("payroll-fetch.js: post() sends the token", true,
            () => Regex.IsMatch(js, "RequestVerificationToken: token"));
    }

    // TODO 12: a check for YOUR ticket
    private static Task MyTicketCheckAsync(string connectionString) =>
        ExpectAsync("MyTicketCheck: the annual tax page's total is the sum " +
            "of its rows", true,
            async () =>
            {
                WebApplication app =
                    await StartMvcAsync(Settings(connectionString));
                try
                {
                    using HttpClient http = new()
                    {
                        BaseAddress = new(Address(app)),
                    };
                    string html = Text((await PageAsync(http,
                        "/reports/annual-tax/2027")).Html);
                    List<decimal> paye = Regex.Matches(html,
                        "₦([0-9,.]+)</td>\\s*</tr>")
                        .Select(m => decimal.Parse(m.Groups[1].Value)).ToList();
                    return paye.Count > 2 && paye[^1] == paye.SkipLast(1).Sum();
                }
                finally
                {
                    await app.StopAsync();
                    await app.DisposeAsync();
                }
            });

    // Ports that only write down what they were told, in order
    private sealed class ForgetSpy : IPayrollFigures, IPayRunStore,
        IEmployeeRegistry
    {
        public List<string> Told { get; } = [];

        public void ForgetRuns() => Told.Add("runs");
        public void ForgetStaff() => Told.Add("staff");

        public Task<IReadOnlyList<MonthTotals>> MonthsAsync() =>
            Task.FromResult<IReadOnlyList<MonthTotals>>([]);
        public Task<IReadOnlyList<DepartmentCost>?> CostsAsync(
            PayPeriod period) =>
            Task.FromResult<IReadOnlyList<DepartmentCost>?>(null);
        public Task<IReadOnlyList<string>> DepartmentsAsync() =>
            Task.FromResult<IReadOnlyList<string>>([]);
        public Task<int> EmployeeCountAsync() => Task.FromResult(0);

        public Task<bool> IsPaidAsync(PayPeriod period) =>
            Task.FromResult(false);
        public Task SaveAsync(RunSummary run)
        {
            Told.Add("saved");
            return Task.CompletedTask;
        }

        public Task<List<RunSummary>> LoadAllAsync() =>
            Task.FromResult<List<RunSummary>>([]);
        public Task<RunSummary?> LoadAsync(PayPeriod period) =>
            Task.FromResult<RunSummary?>(null);
        public Task<List<MonthTotals>> MonthTotalsAsync() =>
            Task.FromResult<List<MonthTotals>>([]);
        public Task<MonthTotals?> MonthTotalsAsync(PayPeriod period) =>
            Task.FromResult<MonthTotals?>(null);

        public Task AddAsync(NewEmployee employee)
        {
            Told.Add("added");
            return Task.CompletedTask;
        }

        public Task<bool> ExistsAsync(string staffId) =>
            Task.FromResult(false);
        public Task<bool> DepartmentExistsAsync(string name) =>
            Task.FromResult(true);
        public Task<DateOnly?> LastPaidDayAsync() =>
            Task.FromResult<DateOnly?>(null);
        public Task UpdateAsync(string staffId, EmployeeChanges changes) =>
            Task.CompletedTask;
        public Task RecordExitAsync(string staffId, DateOnly lastDay) =>
            Task.CompletedTask;
    }
}
