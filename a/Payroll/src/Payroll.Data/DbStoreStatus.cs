using Payroll.Domain;

namespace Payroll.Data;

// The adapter behind the IStoreStatus port: does SQL Server answer?
internal sealed class DbStoreStatus : IStoreStatus
{
    private readonly PayrollDbContext _db;

    public DbStoreStatus(PayrollDbContext db)
    {
        _db = db;
    }

    public Task<bool> CanConnectAsync(CancellationToken cancellationToken) =>
        _db.Database.CanConnectAsync(cancellationToken);
}
