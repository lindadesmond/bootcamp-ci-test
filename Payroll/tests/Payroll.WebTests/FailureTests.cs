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

    [Theory]
    [InlineData(false, HttpStatusCode.InternalServerError)]   // a bug
    [InlineData(true, HttpStatusCode.ServiceUnavailable)]     // it is away
    public async Task A_failure_has_its_own_status_and_no_secrets(bool away,
        HttpStatusCode expected)
    {
        InvalidOperationException crash = new("Login failed on SQL-ABUJA-01");
        Mock<IPayRunStore> broken = new();
        broken.Setup(r => r.MonthTotalsAsync()).ThrowsAsync(
            away ? new PayrollUnavailableException(crash) : crash);
        await using WebApplicationFactory<Program> app =
            _app.WithWebHostBuilder(web => web.ConfigureTestServices(
                services => services.AddScoped(_ => broken.Object)));
        using ApiCaller payroll = new(app);
        await payroll.SignInAsync("test.pay", _app.Password);

        HttpResponseMessage answer = await payroll.GetAsync("/api/runs");

        Assert.Equal(expected, answer.StatusCode);
        Assert.DoesNotContain("SQL-ABUJA-01",
            await answer.Content.ReadAsStringAsync(
                TestContext.Current.CancellationToken));
    }
}
