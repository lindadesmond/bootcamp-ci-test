using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Payroll.Data;
using Payroll.Domain;
using Payroll.Hosting;
using Payroll.Storage;
using Payroll.WebTests;

// One app and one database for ALL the tests of this project: making them
// takes seconds, using them takes milliseconds
[assembly: AssemblyFixture(typeof(PayrollApp))]

namespace Payroll.WebTests;

// The real web app, started inside the test program: the same Program.cs,
// the same services, the same pipeline. Only the network is not real, and
// the database is one of our own.
public sealed class PayrollApp : WebApplicationFactory<Program>, IAsyncLifetime
{
    private const string Prefix = "PayrollTests_";

    // Made up ONCE. ConfigureWebHost runs again for each app made with
    // WithWebHostBuilder: a name made up in there would be another one
    private readonly string _database = Prefix + Guid.NewGuid().ToString("N");

    // New for each run: no password in the source, not even one for tests
    public string Password { get; } = $"Test-{Guid.NewGuid():N}";

    private readonly DirectoryInfo _files =
        Directory.CreateTempSubdirectory("payroll-tests-");

    // TODO 7: a database of our own, and it goes away again.
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        // Your secrets are read while DEVELOPING only. In "Testing" the app
        // knows what we tell it here, and nothing else.
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:Payroll",
            OwnDatabase(_database));
        // Only what went wrong: thousands of SQL lines hide the one red test
        builder.UseSetting("Logging:LogLevel:Default", "Warning");
        builder.UseSetting("Logging:LogLevel:Microsoft.EntityFrameworkCore",
            "Warning");
        // Files and e-mail: a folder that is thrown away as well
        builder.UseSetting("Documents:Folder", _files.FullName);
        builder.UseSetting("Mail:Folder", _files.FullName);
    }

    public override async ValueTask DisposeAsync()
    {
        await using (AsyncServiceScope scope = Services.CreateAsyncScope())
        {
            PayrollDbContext db = scope.ServiceProvider
                .GetRequiredService<PayrollDbContext>();
            MustBeOurs(db);
            await db.Database.EnsureDeletedAsync();
        }
        await base.DisposeAsync();
        _files.Delete(recursive: true);
    }

    // ---- given ----

    // xUnit calls this once, before the first test: the migrations, three
    // paid months, and somebody for each role
    public async ValueTask InitializeAsync()
    {
        await using AsyncServiceScope scope = Services.CreateAsyncScope();
        IServiceProvider services = scope.ServiceProvider;
        MustBeOurs(services.GetRequiredService<PayrollDbContext>());

        await services.GetRequiredService<IStoreSetup>().UpdateAsync();
        PayrollService payroll = services.GetRequiredService<PayrollService>();
        foreach (string month in new[] { "2027-01", "2027-02", "2027-03" })
        {
            PayPeriod period = PayPeriod.Parse(month).Value;
            await payroll.ImportAsync(await new CsvEmployeeSource(
                Path.Combine(AppContext.BaseDirectory, "samples", month))
                .LoadAsync(), period);
            await payroll.PayAsync(period, new SilentReport());
        }
        AccountService accounts = services.GetRequiredService<AccountService>();
        await accounts.AddAsync("test.hr", Password, PayrollRoles.HR, null);
        await accounts.AddAsync("test.pay", Password, PayrollRoles.Payroll,
            null);
        await accounts.AddAsync("test.self", Password, PayrollRoles.Employee,
            "SF001");
    }

    // The server and the login from YOUR connection string (user-secrets,
    // or an environment variable in next week's pipeline), another database
    private static string OwnDatabase(string name)
    {
        string? yours = new ConfigurationBuilder()
            .AddUserSecrets<PayrollApp>(optional: true)
            .AddEnvironmentVariables().Build()
            .GetConnectionString("Payroll");
        return new SqlConnectionStringBuilder(yours
            ?? throw new InvalidOperationException(
                "ConnectionStrings:Payroll is not set (see the README)"))
        {
            InitialCatalog = name,
        }.ConnectionString;
    }

    // The belt and braces: these tests FILL and DELETE a database. If a
    // mistake in the settings points them at yours, they stop here.
    private static void MustBeOurs(PayrollDbContext db)
    {
        string name = db.Database.GetDbConnection().Database;
        if (!name.StartsWith(Prefix))
        {
            throw new InvalidOperationException(
                $"TODO 7: the tests must not touch the database '{name}'");
        }
    }
}
