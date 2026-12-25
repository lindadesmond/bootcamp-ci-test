using System.Net;
using System.Text.Json;

namespace Payroll.WebTests;

// TODO 9. A whole journey: from the JSON, through the rules, into SQL Server
// and back.
public class EmployeeTests
{
    private readonly PayrollApp _app;

    public EmployeeTests(PayrollApp app)
    {
        _app = app;
    }

    // Every test adds somebody of its OWN (the staff id): the tests share
    // one database and run at the same time
    private static object NewPerson(string staffId, string name,
        string hired = "2027-04-01", int basic = 200_000) => new
        {
            staffId,
            name,
            department = "Sales",
            kind = "Salaried",
            hireDate = hired,
            annualRent = 0,
            salary = new
            {
                basic, housing = 0, transport = 0, other = 0,
                joinsNhf = false,
            },
        };

    [Fact]
    public async Task Somebody_is_added_corrected_and_read_back()
    {
        using ApiCaller hr = new(_app);
        await hr.SignInAsync("test.hr", _app.Password);

        HttpResponseMessage added = await hr.PostAsync("/api/employees",
            NewPerson("TB001", "Kemi Balogun"));
        Assert.Equal(HttpStatusCode.Created, added.StatusCode);
        string url = added.Headers.Location!.PathAndQuery;

        HttpResponseMessage saved = await hr.PutAsync(url,
            new { name = "Kemi Ade", department = "HR", annualRent = 0 });
        Assert.Equal(HttpStatusCode.NoContent, saved.StatusCode);

        JsonElement kemi = await ApiCaller.JsonAsync(await hr.GetAsync(url));
        Assert.Equal("Kemi Ade", kemi.GetProperty("name").GetString());
        Assert.Equal("HR", kemi.GetProperty("department").GetString());
    }

    [Fact]
    public async Task A_field_we_never_offered_is_refused()
    {
        using ApiCaller hr = new(_app);
        await hr.SignInAsync("test.hr", _app.Password);

        HttpResponseMessage answer = await hr.PutAsync("/api/employees/SF001",
            new { name = "Amaka Obi", department = "Finance",
                annualRent = 0, status = "Exited" });

        Assert.Equal(HttpStatusCode.BadRequest, answer.StatusCode);
    }

    [Fact]
    public async Task Nobody_joins_in_a_paid_month()
    {
        using ApiCaller hr = new(_app);
        await hr.SignInAsync("test.hr", _app.Password);

        HttpResponseMessage answer = await hr.PostAsync("/api/employees",
            NewPerson("TB003", "Too Late", hired: "2027-03-31"));

        // 409 with the reason - and nobody was added
        Assert.Equal(HttpStatusCode.Conflict, answer.StatusCode);
        Assert.Equal("month.paid", await ApiCaller.CodeAsync(answer));
        Assert.Equal(HttpStatusCode.NotFound,
            (await hr.GetAsync("/api/employees/TB003")).StatusCode);
    }

    [Fact]
    public async Task A_salary_below_the_minimum_wage_is_refused()
    {
        using ApiCaller hr = new(_app);
        await hr.SignInAsync("test.hr", _app.Password);

        HttpResponseMessage answer = await hr.PostAsync("/api/employees",
            NewPerson("TB004", "Paid Too Little", basic: 69_999));

        Assert.Equal(HttpStatusCode.BadRequest, answer.StatusCode);
        Assert.Equal("employee.minimumWage",
            await ApiCaller.CodeAsync(answer));
    }
}
