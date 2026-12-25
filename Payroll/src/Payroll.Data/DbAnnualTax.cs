using Microsoft.EntityFrameworkCore;
using Payroll.Domain;

namespace Payroll.Data;

// The adapter behind IAnnualTax (Week 14). ONE query, whatever the number of
// people: SQL Server does the grouping and the adding up, and sends back one
// row for each person instead of every payslip.
internal sealed class DbAnnualTax : IAnnualTax
{
    private readonly PayrollDbContext _db;

    public DbAnnualTax(PayrollDbContext db)
    {
        _db = db;
    }

    public Task<List<AnnualTaxLine>> ForYearAsync(int year,
        CancellationToken cancellationToken = default)
    {
        DateOnly first = new(year, 1, 1);
        DateOnly next = first.AddYears(1);
        return _db.Payslips
            .AsNoTracking()
            .Where(p => p.PayRun.PeriodStart >= first
                && p.PayRun.PeriodStart < next)
            .GroupBy(p => new { p.StaffId, p.Employee.Name })
            .OrderBy(g => g.Key.StaffId)
            .Select(g => new AnnualTaxLine(g.Key.StaffId, g.Key.Name,
                g.Count(), g.Sum(p => p.Gross), g.Sum(p => p.Pension),
                g.Sum(p => p.Nhf), g.Sum(p => p.Paye)))
            .ToListAsync(cancellationToken);
    }
}
