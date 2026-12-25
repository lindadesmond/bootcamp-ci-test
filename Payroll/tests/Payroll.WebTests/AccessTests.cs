using System.Net;

namespace Payroll.WebTests;

// TODO 8. Who may open what: the whole table, not one lucky example.
public class AccessTests
{
    private readonly PayrollApp _app;

    public AccessTests(PayrollApp app)
    {
        _app = app;
    }

    [Theory]
    [InlineData("test.hr", "/employees", true)]
    [InlineData("test.hr", "/runs", false)]
    [InlineData("test.hr", "/dashboard", false)]
    [InlineData("test.pay", "/employees", true)]
    [InlineData("test.pay", "/employees/new", false)]
    [InlineData("test.pay", "/runs/2027-03", true)]
    [InlineData("test.self", "/employees", false)]
    [InlineData("test.self", "/runs", false)]
    [InlineData("test.self", "/my-payslips", true)]
    public async Task Each_role_opens_its_own_pages(string user, string page,
        bool allowed)
    {
        using Browser browser = new(_app);
        await browser.SignInAsync(user, _app.Password);

        HttpResponseMessage answer = await browser.GetAsync(page);

        if (allowed)
        {
            Assert.Equal(HttpStatusCode.OK, answer.StatusCode);
        }
        else
        {
            Assert.Equal("/account/denied",
                answer.Headers.Location?.AbsolutePath);
        }
    }

    [Theory]
    [InlineData("/")]
    [InlineData("/employees")]
    [InlineData("/runs/2027-03")]
    [InlineData("/my-payslips")]
    public async Task A_stranger_is_sent_to_the_sign_in_page(string page)
    {
        using Browser browser = new(_app);

        HttpResponseMessage answer = await browser.GetAsync(page);

        Assert.Equal(HttpStatusCode.Redirect, answer.StatusCode);
        Assert.Equal("/account/sign-in",
            answer.Headers.Location?.AbsolutePath);
    }

    [Fact]
    public async Task A_wrong_password_gives_no_cookie()
    {
        using Browser browser = new(_app);

        HttpResponseMessage answer = await browser.PostAsync(
            "/account/sign-in", ("UserName", "test.self"),
            ("Password", "Wrong-password-1"));

        Assert.Equal(HttpStatusCode.OK, answer.StatusCode);   // the form again
        Assert.False(answer.Headers.TryGetValues("Set-Cookie",
            out IEnumerable<string>? cookies)
            && cookies.Any(c => c.StartsWith("payroll.signin")));
    }
}
