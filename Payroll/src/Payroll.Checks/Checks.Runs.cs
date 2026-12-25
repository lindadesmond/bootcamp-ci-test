using System.Text.Json;
using Microsoft.AspNetCore.Builder;

namespace Payroll.Checks;

// Known answers for Week 13 Track B: GET /api/runs/next and POST /api/runs.
// They pay April 2027 in the checks' own database.
public static partial class Checks
{
    private static async Task Week13Async(string connectionString)
    {
        Section("Week 13: paying a month over HTTP");
        WebApplication app = await StartWebAsync(Settings(connectionString),
            new LogCapture());
        try
        {
            string address = Address(app);
            using HttpClient pay = await SignedInAsync(address, "check.pay");
            using HttpClient hr = await SignedInAsync(address, "check.hr");
            await ExpectAsync("A salary below the minimum wage is refused",
                "400 employee.minimumWage",
                () => StatusAndCodeAsync(hr, HttpMethod.Post,
                    "/api/employees", new
                    {
                        staffId = "SF099", name = "Check Person",
                        department = "Sales", kind = "Salaried",
                        hireDate = "2027-04-01", annualRent = 0,
                        salary = new
                        {
                            basic = 50_000, housing = 10_000, transport = 0,
                            other = 9_999, joinsNhf = false,
                        },
                    }));
            await PayingAsync(pay, hr);
        }
        finally
        {
            await app.StopAsync();
            await app.DisposeAsync();
        }
    }

    private static async Task PayingAsync(HttpClient pay, HttpClient hr)
    {
        (int status, JsonElement next) = await CallAsync(pay, HttpMethod.Get,
            "/api/runs/next", null);
        List<string> casuals = status != 200 ? [] : next
            .GetProperty("casuals").EnumerateArray()
            .Select(c => c.GetProperty("staffId").GetString()!).ToList();
        Expect("The next month is April: 30 days, and its casual staff",
            "200 2027-04 30 CW001 CW002 CW003 CW006 CW007",
            () => $"{status} {next.GetProperty("month")} " +
                $"{next.GetProperty("days")} {string.Join(' ', casuals)}");

        Task<string> Pay(HttpClient who, string month,
            IEnumerable<(string Id, int Days)> days) =>
            StatusAndCodeAsync(who, HttpMethod.Post, "/api/runs",
                new
                {
                    month,
                    timesheets = days.Select(d =>
                        new { staffId = d.Id, daysWorked = d.Days }),
                });
        List<(string, int)> twenty = casuals.Select(id => (id, 20)).ToList();

        await ExpectAsync("HR may not pay, or see who needs a timesheet",
            "403 403",
            async () => (await Pay(hr, "2027-04", twenty)).Split(' ')[0] +
                " " + (await CallAsync(hr, HttpMethod.Get, "/api/runs/next",
                    null)).Status);
        await ExpectAsync("March is paid; May is not next",
            "409 run.paid | 409 run.order",
            async () => $"{await Pay(pay, "2027-03", twenty)} | " +
                await Pay(pay, "2027-05", twenty));
        await ExpectAsync("A timesheet missing, a stranger, 31 days in April",
            "400 timesheet.missing | 400 timesheet.unknown | " +
            "400 timesheet.days",
            async () => $"{await Pay(pay, "2027-04", twenty.Skip(1))} | " +
                $"{await Pay(pay, "2027-04", twenty.Append(("SF001", 1)))}" +
                $" | {await Pay(pay, "2027-04", twenty.Skip(1)
                    .Append((casuals[0], 31)))}");
        await ExpectAsync("No month at all, and 32 days: 400", "400 400",
            async () => (await Pay(pay, "April", twenty)).Split(' ')[0] +
                " " + (await Pay(pay, "2027-04", [("CW001", 32)]))
                    .Split(' ')[0]);
        await ExpectAsync("After every refusal, April is still not paid",
            "404", async () => (await CallAsync(pay, HttpMethod.Get,
                "/api/runs/2027-04", null)).Status.ToString());
        await ExpectAsync("Paid: 201, the run, and Sunday's 20 days",
            "201 run.paid 20 130000",
            async () =>
            {
                string first = await Pay(pay, "2027-04", twenty);
                string again = await Pay(pay, "2027-04", twenty);
                JsonElement slip = (await CallAsync(pay, HttpMethod.Get,
                    "/api/employees/CW001/payslips/2027-04", null)).Body;
                return $"{first.Split(' ')[0]} {again.Split(' ')[1]} " +
                    $"{slip.GetProperty("days")} " +
                    $"{slip.GetProperty("gross").GetDecimal():0}";
            });
        await ExpectAsync("...and then May is next", "2027-05",
            async () => (await CallAsync(pay, HttpMethod.Get,
                "/api/runs/next", null)).Body.GetProperty("month")
                .GetString());
    }
}
