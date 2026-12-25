using System.Net;

namespace Payroll.WebTests;

// Given. Red until TODO 7 is done: then the app starts, with a database of
// its own, and says that it is healthy.
public class StartTests
{
    private readonly PayrollApp _app;

    public StartTests(PayrollApp app)
    {
        _app = app;
    }

    [Fact]
    public async Task The_app_starts_and_is_healthy()
    {
        using ApiCaller caller = new(_app);

        HttpResponseMessage answer = await caller.GetAsync("/health");

        Assert.Equal(HttpStatusCode.OK, answer.StatusCode);
    }
}
