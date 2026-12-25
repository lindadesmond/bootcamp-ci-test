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
}
