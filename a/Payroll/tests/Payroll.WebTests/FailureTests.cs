using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Payroll.Domain;

namespace Payroll.WebTests;

// TODO 10. What we cannot do to a real database: break it when we like.
// Everything is real except ONE service.
public class FailureTests
{
    private readonly PayrollApp _app;

    public FailureTests(PayrollApp app)
    {
        _app = app;
    }

    [Fact]
    public async Task A_crash_shows_a_friendly_page_and_no_secrets()
    {
        Mock<IPayRunStore> broken = new();
        broken.Setup(r => r.MonthTotalsAsync()).ThrowsAsync(
            new InvalidOperationException("Login failed on SQL-ABUJA-01"));
        await using WebApplicationFactory<Program> app =
            _app.WithWebHostBuilder(web => web.ConfigureTestServices(
                services => services.AddScoped(_ => broken.Object)));
        using Browser payroll = new(app);
        await payroll.SignInAsync("test.pay", _app.Password);

        HttpResponseMessage answer = await payroll.GetAsync("/runs");

        Assert.Equal(HttpStatusCode.InternalServerError, answer.StatusCode);
        string page = await Browser.TextAsync(answer);
        Assert.Contains("Something went wrong", page);
        Assert.DoesNotContain("SQL-ABUJA-01", page);
    }

    // Week 17: the server asks this page after every deployment
    [Fact]
    public async Task Health_answers_without_a_sign_in()
    {
        using HttpClient server = _app.CreateClient();

        Assert.Equal("Healthy", await server.GetStringAsync("/health",
            TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Health_says_so_when_the_database_is_gone()
    {
        CancellationToken stop = TestContext.Current.CancellationToken;
        Mock<IStoreStatus> gone = new();
        gone.Setup(s => s.CanConnectAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);
        await using WebApplicationFactory<Program> app =
            _app.WithWebHostBuilder(web => web.ConfigureTestServices(
                services => services.AddScoped(_ => gone.Object)));
        using HttpClient server = app.CreateClient();

        HttpResponseMessage answer = await server.GetAsync("/health",
            stop);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, answer.StatusCode);
        Assert.Equal("Unhealthy",
            await answer.Content.ReadAsStringAsync(stop));
    }
}
