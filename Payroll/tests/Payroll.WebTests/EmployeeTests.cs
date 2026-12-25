using System.Net;

namespace Payroll.WebTests;

// TODO 9. A whole journey: from the form, through the rules, into SQL Server
// and back onto a page.
public class EmployeeTests
{
    private readonly PayrollApp _app;

    public EmployeeTests(PayrollApp app)
    {
        _app = app;
    }

    // Every test adds somebody of its OWN (the staff id): the tests share
    // one database and run at the same time
    private static (string, string)[] NewPerson(string staffId, string name,
        string hired = "2027-04-01") =>
    [
        ("StaffId", staffId), ("Name", name), ("Department", "Sales"),
        ("Kind", "Salaried"), ("HireDate", hired), ("AnnualRent", "0"),
        ("Basic", "200000"), ("Housing", "80000"), ("Transport", "40000"),
        ("Other", "0"), ("JoinsNhf", "false"),
    ];

    [Fact]
    public async Task Somebody_who_is_added_is_on_the_list()
    {
        using Browser hr = new(_app);
        await hr.SignInAsync("test.hr", _app.Password);

        HttpResponseMessage added = await hr.PostAsync("/employees/new",
            NewPerson("TA001", "Kemi Balogun"));

        Assert.Equal("/employees/TA001",
            added.Headers.Location?.OriginalString);
        Assert.Contains("Kemi Balogun",
            await hr.ReadAsync("/employees?q=TA001"));
    }

    [Fact]
    public async Task A_name_is_text_and_never_a_script()
    {
        using Browser hr = new(_app);
        await hr.SignInAsync("test.hr", _app.Password);

        await hr.PostAsync("/employees/new",
            NewPerson("TA002", "<script>alert(1)</script>"));

        string page = await hr.ReadAsync("/employees/TA002");
        Assert.Contains("&lt;script&gt;alert(1)", page);
        Assert.DoesNotContain("<script>alert(1)", page);
    }

    [Fact]
    public async Task Nobody_joins_in_a_paid_month()
    {
        using Browser hr = new(_app);
        await hr.SignInAsync("test.hr", _app.Password);

        HttpResponseMessage answer = await hr.PostAsync("/employees/new",
            NewPerson("TA003", "Too Late", hired: "2027-03-31"));

        // The form again, with the reason - and nobody was added
        Assert.Contains("already been paid", await Browser.TextAsync(answer));
        Assert.Equal(HttpStatusCode.NotFound,
            (await hr.GetAsync("/employees/TA003")).StatusCode);
    }

    [Fact]
    public async Task A_form_without_our_token_is_refused()
    {
        using Browser hr = new(_app);
        await hr.SignInAsync("test.hr", _app.Password);

        HttpResponseMessage answer = await hr.PostWithoutTokenAsync(
            "/employees/new", NewPerson("TA004", "From Another Site"));

        Assert.Equal(HttpStatusCode.BadRequest, answer.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await hr.GetAsync("/employees/TA004")).StatusCode);
    }
}
