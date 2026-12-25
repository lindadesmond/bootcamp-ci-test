using Microsoft.EntityFrameworkCore.Design;
using Microsoft.Extensions.Configuration;
using Payroll.Data;
using Payroll.Domain;

namespace Payroll.Cli;

// dotnet ef ... --context AccountsDbContext calls this (Week 10), as
// PayrollDbContextFactory does for the payroll: the same secret, the same
// database.
public sealed class AccountsDbContextFactory
    : IDesignTimeDbContextFactory<AccountsDbContext>
{
    public AccountsDbContext CreateDbContext(string[] args)
    {
        IConfiguration config = new ConfigurationBuilder()
            .AddUserSecrets<AccountsDbContextFactory>(optional: true)
            .AddEnvironmentVariables()
            .Build();
        string connectionString = config.GetConnectionString("Payroll")
            ?? throw new PayrollDataException("ConnectionStrings:Payroll",
                "not set - see the README: dotnet user-secrets set ...");
        return new AccountsDbContext(
            AccountsDbContext.Options(connectionString));
    }
}
