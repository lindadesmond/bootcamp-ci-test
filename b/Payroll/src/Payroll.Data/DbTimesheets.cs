using Microsoft.EntityFrameworkCore;
using Payroll.Domain;

namespace Payroll.Data;

// The adapter behind the ITimesheets port (Week 13 Track B)
internal sealed class DbTimesheets : ITimesheets
{
    private readonly PayrollDbContext _db;

    public DbTimesheets(PayrollDbContext db)
    {
        _db = db;
    }

    // Here for some of the month, and not suspended on its last day: the
    // same people DbEmployeeSource asks a timesheet of
    public Task<List<CasualWorker>> WorkersAsync(PayPeriod period)
    {
        DateOnly start = period.Start;
        DateOnly end = period.End;
        return _db.Employees.AsNoTracking()
            .Where(e => e.Kind == "Daily" && e.HireDate <= end
                && (e.ExitDate == null || e.ExitDate >= start))
            .Where(e => e.StatusChanges
                .Where(s => s.EffectiveFrom <= end)
                .OrderByDescending(s => s.EffectiveFrom)
                .Select(s => s.Status)
                .FirstOrDefault() != nameof(EmploymentStatus.Suspended))
            .OrderBy(e => e.StaffId)
            .Select(e => new CasualWorker(e.StaffId, e.Name,
                e.Department.Name))
            .ToListAsync();
    }

    public async Task SaveAsync(PayPeriod period,
        IReadOnlyDictionary<string, int> days)
    {
        DateOnly start = period.Start;
        List<TimesheetEntity> there = await _db.Timesheets
            .Where(t => t.PeriodStart == start)
            .ToListAsync();
        foreach ((string staffId, int worked) in days)
        {
            TimesheetEntity? row = there
                .SingleOrDefault(t => t.StaffId == staffId);
            if (row is null)
            {
                row = new() { StaffId = staffId, PeriodStart = start };
                _db.Timesheets.Add(row);
            }
            row.DaysWorked = (byte)worked;
        }
        await _db.SaveChangesAsync();
    }
}
