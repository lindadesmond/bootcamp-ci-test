using Payroll.Domain;

namespace Payroll.Data;

// The adapter behind the IEmployeeStore port: employees in SQL Server.
internal sealed class DbEmployeeStore : IEmployeeStore
{
    private readonly PayrollDbContext _db;
    private readonly PayrollImporter _importer;

    public DbEmployeeStore(PayrollDbContext db, PayrollImporter importer)
    {
        _db = db;
        _importer = importer;
    }

    // A source needs the month, known only when asked: made here, not by the
    // container
    public IEmployeeSource ForMonth(PayPeriod period) =>
        new DbEmployeeSource(_db, period);

    public Task<ImportSummary> ImportAsync(EmployeeBatch batch,
        PayPeriod period) => _importer.ImportAsync(batch, period);
}
