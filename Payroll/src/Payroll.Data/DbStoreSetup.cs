using Microsoft.EntityFrameworkCore;
using Payroll.Domain;

namespace Payroll.Data;

// The adapter behind IStoreSetup: runs the migrations of both contexts, as
// "dotnet ef database update" does. Those already done are left out.
internal sealed class DbStoreSetup : IStoreSetup
{
    private readonly PayrollDbContext _payroll;
    private readonly AccountsDbContext _accounts;

    public DbStoreSetup(PayrollDbContext payroll, AccountsDbContext accounts)
    {
        _payroll = payroll;
        _accounts = accounts;
    }

    public async Task UpdateAsync()
    {
        await _payroll.Database.MigrateAsync();
        await _accounts.Database.MigrateAsync();
    }
}
