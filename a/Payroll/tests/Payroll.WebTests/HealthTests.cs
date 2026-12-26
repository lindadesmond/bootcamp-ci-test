using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Payroll.Domain;

namespace Payroll.WebTests;

// Week 17, TODO 6: the server asks this page after every deployment.
public class HealthTests
{
    private readonly PayrollApp _app;

    public HealthTests(PayrollApp app)
    {
        _app = app;
    }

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

        HttpResponseMessage answer = await server.GetAsync("/health", stop);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, answer.StatusCode);
        Assert.Equal("Unhealthy",
            await answer.Content.ReadAsStringAsync(stop));
    }
}
