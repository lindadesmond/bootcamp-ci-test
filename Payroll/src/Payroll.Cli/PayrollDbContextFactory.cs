using Microsoft.EntityFrameworkCore.Design;
using Microsoft.Extensions.Configuration;
using Payroll.Data;
using Payroll.Domain;

namespace Payroll.Cli;

// dotnet ef calls this to make a PayrollDbContext when it builds or applies
// migrations ("design time"). It reads the same secret as the program.
public sealed class PayrollDbContextFactory
    : IDesignTimeDbContextFactory<PayrollDbContext>
{
    public PayrollDbContext CreateDbContext(string[] args)
    {
        IConfiguration config = new ConfigurationBuilder()
            .AddUserSecrets<PayrollDbContextFactory>(optional: true)
            .AddEnvironmentVariables()
            .Build();
        string connectionString = config.GetConnectionString("Payroll")
            ?? throw new PayrollDataException("ConnectionStrings:Payroll",
                "not set - see the README: dotnet user-secrets set ...");
        return new PayrollDbContext(PayrollDbContext.Options(connectionString));
    }
}
