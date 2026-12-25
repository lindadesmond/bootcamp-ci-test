using System.Net;

namespace Payroll.WebTests;

// Given. Red until TODO 7 is done: then the app starts, with a database of
// its own, and shows its first page.
public class StartTests
{
    private readonly PayrollApp _app;

    public StartTests(PayrollApp app)
    {
        _app = app;
    }

    [Fact]
    public async Task The_app_starts_and_shows_the_sign_in_page()
    {
        using Browser browser = new(_app);

        HttpResponseMessage answer = await browser.GetAsync("/account/sign-in");

        Assert.Equal(HttpStatusCode.OK, answer.StatusCode);
    }
}
