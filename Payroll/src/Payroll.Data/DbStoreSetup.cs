using Microsoft.EntityFrameworkCore;
using Payroll.Domain;

namespace Payroll.Data;

// The adapter behind IStoreSetup: runs the migrations of both contexts, as
// "dotnet ef database update" does. Those already done are left out.
//
// Two contexts of its own, WITHOUT Week 14's UnavailableInterceptor: EF Core
// asks "is there a database?" by opening it, and must see SQL Server's own
// error ("no such database") to know that it has to make one.
internal sealed class DbStoreSetup : IStoreSetup
{
    private readonly string _connectionString;

    public DbStoreSetup(PayrollDbContext db)
    {
        _connectionString = db.Database.GetConnectionString()!;
    }

    public async Task UpdateAsync()
    {
        await using PayrollDbContext payroll =
            new(PayrollDbContext.Options(_connectionString));
        await payroll.Database.MigrateAsync();
        await using AccountsDbContext accounts =
            new(AccountsDbContext.Options(_connectionString));
        await accounts.Database.MigrateAsync();
    }
}
