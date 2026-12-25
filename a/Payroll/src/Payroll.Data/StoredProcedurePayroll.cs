using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Payroll.Domain;

namespace Payroll.Data;

// Runs Week 5's usp_RunMonthlyPayroll from C# - as a cross-check, not to pay
// anyone: everything happens inside a transaction that is rolled back, so
// the database is left exactly as it was.
internal sealed class StoredProcedurePayroll : IPayslipCrossCheck
{
    private readonly PayrollDbContext _db;

    public StoredProcedurePayroll(PayrollDbContext db)
    {
        _db = db;
    }

    // The payslips the procedure works out for a month.
    public async Task<List<PayslipLine>> TryMonthAsync(PayPeriod period)
    {
        DateOnly start = period.Start;
        await using IDbContextTransaction transaction =
            await _db.Database.BeginTransactionAsync();

        // A month the C# program already paid is taken out first (inside the
        // transaction, so it comes back at the end). ExecuteDelete sends one
        // DELETE without loading anything.
        await _db.Payslips.Where(p => p.PayRun.PeriodStart == start)
            .ExecuteDeleteAsync();
        await _db.PayRuns.Where(r => r.PeriodStart == start)
            .ExecuteDeleteAsync();
        try
        {
            // An interpolated string: {start} is sent as a parameter (@p0),
            // never pasted into the SQL text, so it cannot inject SQL.
            await _db.Database.ExecuteSqlAsync(
                $"EXEC dbo.usp_RunMonthlyPayroll @PeriodStart = {start}");
        }
        catch (SqlException ex) when (ex.Number >= 50000)
        {
            // The procedure's own THROW (50001-50004): expected trouble
            throw new PayrollDataException(
                $"usp_RunMonthlyPayroll {period.Key}", ex.Message, ex);
        }
        List<PayslipLine> lines = await _db.Payslips
            .AsNoTracking()
            .Where(p => p.PayRun.PeriodStart == start)
            .OrderBy(p => p.StaffId)
            .Select(p => new PayslipLine(p.StaffId, p.Employee.Name,
                p.Department.Name, p.Employee.Kind, p.Days, p.Gross, p.Pension,
                p.Nhf, p.Paye, p.Net, p.EmployerPension))
            .ToListAsync();
        await transaction.RollbackAsync();
        return lines;
    }
}
