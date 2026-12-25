using System.Net;

namespace Payroll.WebTests;

// TODO 8. Who may ask what: the whole table, not one lucky example.
public class AccessTests
{
    private readonly PayrollApp _app;

    public AccessTests(PayrollApp app)
    {
        _app = app;
    }

    [Theory]
    [InlineData("test.hr", "/api/employees", true)]
    [InlineData("test.hr", "/api/runs", false)]
    [InlineData("test.hr", "/api/employees/SF001/payslips", false)]
    [InlineData("test.pay", "/api/employees", true)]
    [InlineData("test.pay", "/api/employees/SF001/payslips", true)]
    [InlineData("test.pay", "/api/runs/2027-03", true)]
    [InlineData("test.self", "/api/employees", false)]
    [InlineData("test.self", "/api/runs", false)]
    [InlineData("test.self", "/api/me/payslips", true)]
    public async Task Each_role_reads_its_own_data(string user, string url,
        bool allowed)
    {
        using ApiCaller caller = new(_app);
        await caller.SignInAsync(user, _app.Password);

        HttpResponseMessage answer = await caller.GetAsync(url);

        Assert.Equal(allowed ? HttpStatusCode.OK : HttpStatusCode.Forbidden,
            answer.StatusCode);
    }

    [Theory]
    [InlineData("/api/about")]
    [InlineData("/api/employees")]
    [InlineData("/api/runs/2027-03")]
    [InlineData("/api/me/payslips")]
    public async Task A_stranger_is_told_401(string url)
    {
        using ApiCaller caller = new(_app);

        HttpResponseMessage answer = await caller.GetAsync(url);

        Assert.Equal(HttpStatusCode.Unauthorized, answer.StatusCode);
    }

    [Fact]
    public async Task A_wrong_password_gives_no_token()
    {
        using ApiCaller caller = new(_app);

        HttpResponseMessage answer = await caller.PostAsync(
            "/api/auth/sign-in",
            new { userName = "test.self", password = "Wrong-password-1" });

        Assert.Equal(HttpStatusCode.Unauthorized, answer.StatusCode);
        Assert.Equal("signin.failed", await ApiCaller.CodeAsync(answer));
    }
}
