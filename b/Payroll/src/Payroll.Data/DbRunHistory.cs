using Microsoft.EntityFrameworkCore;
using Payroll.Domain;

namespace Payroll.Data;

// Finished months kept in PayRuns and Payslips. The adapter behind the
// IPayRunStore port (Week 8): the application asks the port, and only this
// class knows it is SQL Server and EF Core underneath.
internal sealed class DbRunHistory : IPayRunStore
{
    private readonly PayrollDbContext _db;

    public DbRunHistory(PayrollDbContext db)
    {
        _db = db;
    }

    public Task<bool> IsPaidAsync(PayPeriod period) =>
        _db.PayRuns.AnyAsync(r => r.PeriodStart == period.Start);

    public async Task SaveAsync(RunSummary run)
    {
        DateOnly start = run.Period.Start;
        if (await IsPaidAsync(run.Period))
        {
            throw new PayrollDataException($"pay run {run.Period.Key}",
                "that month has already been paid");
        }
        Dictionary<string, int> departments = await _db.Departments
            .ToDictionaryAsync(d => d.Name, d => d.DepartmentId);

        PayRunEntity payRun = new() { PeriodStart = start };
        foreach (PayslipLine line in run.Payslips)
        {
            payRun.Payslips.Add(new PayslipEntity
            {
                StaffId = line.StaffId,
                DepartmentId = departments[line.Department],
                Days = (byte)line.Days,
                Gross = line.Gross,
                Pension = line.Pension,
                Nhf = line.Nhf,
                Paye = line.Paye,
                EmployerPension = line.EmployerPension,
            });
        }
        // Add the run: EF Core adds its payslips too. SaveChanges sends every
        // INSERT in ONE transaction - all of them are saved, or none.
        _db.PayRuns.Add(payRun);
        await _db.SaveChangesAsync();
    }

    public Task<List<RunSummary>> LoadAllAsync() => ProjectAsync(_db.PayRuns);

    // One month, or null if it has not been paid (Week 7)
    public async Task<RunSummary?> LoadAsync(PayPeriod period) =>
        (await ProjectAsync(_db.PayRuns
            .Where(r => r.PeriodStart == period.Start))).SingleOrDefault();

    private static async Task<List<RunSummary>> ProjectAsync(
        IQueryable<PayRunEntity> payRuns)
    {
        // One query for every run and its payslips, with the names joined in.
        // Without the Select, EF Core would load whole entities and track them.
        var runs = await payRuns
            .AsNoTracking()
            .OrderBy(r => r.PeriodStart)
            .Select(r => new
            {
                r.PeriodStart,
                Lines = r.Payslips
                    .OrderBy(p => p.StaffId)
                    .Select(p => new PayslipLine(p.StaffId, p.Employee.Name,
                        p.Department.Name, p.Employee.Kind, p.Days, p.Gross,
                        p.Pension, p.Nhf, p.Paye, p.Net, p.EmployerPension))
                    .ToList(),
            })
            .ToListAsync();

        List<RunSummary> summaries = [];
        foreach (var run in runs)
        {
            PayPeriod period = new(run.PeriodStart.Year, run.PeriodStart.Month);
            summaries.Add(new RunSummary(period, run.Lines));
        }
        return summaries;
    }

    // The totals Week 5's view vw_PayRunTotals works out, read through EF Core.
    public Task<List<PayRunTotalsView>> TotalsAsync() =>
        _db.PayRunTotals.AsNoTracking().OrderBy(t => t.PeriodStart)
            .ToListAsync();

    public Task<PayRunTotalsView?> TotalsAsync(PayPeriod period) =>
        _db.PayRunTotals.AsNoTracking()
            .SingleOrDefaultAsync(t => t.PeriodStart == period.Start);

    // The port's answers: Domain records, not the view's entity class
    public async Task<List<MonthTotals>> MonthTotalsAsync() =>
        (await TotalsAsync()).Select(ToTotals).ToList();

    public async Task<MonthTotals?> MonthTotalsAsync(PayPeriod period) =>
        await TotalsAsync(period) is { } totals ? ToTotals(totals) : null;

    private static MonthTotals ToTotals(PayRunTotalsView t) =>
        new(t.PeriodStart.ToString("yyyy-MM"), t.People, t.Gross, t.Paye,
            t.Pension, t.Nhf, t.Net, t.EmployerCost);
}
