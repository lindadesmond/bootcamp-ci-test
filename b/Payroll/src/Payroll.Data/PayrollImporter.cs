using Microsoft.EntityFrameworkCore;
using Payroll.Domain;

namespace Payroll.Data;

// Brings one month's CSV files (read by Week 4's CsvEmployeeSource) into the
// database. New people are added; for people already there, a different
// status or pay becomes a NEW history row from the 1st of the month, and the
// month's timesheet is written. Running it twice changes nothing more.
internal sealed class PayrollImporter
{
    private readonly PayrollDbContext _db;

    public PayrollImporter(PayrollDbContext db)
    {
        _db = db;
    }

    public async Task<ImportSummary> ImportAsync(EmployeeBatch batch,
        PayPeriod period)
    {
        List<string> ids = batch.Employees.Select(e => e.StaffId).ToList();
        // Tracked (no AsNoTracking): EF Core remembers each value it loaded,
        // so SaveChanges can work out what we changed. Include loads the
        // history rows too; AsSplitQuery sends one query per Include instead
        // of one huge join.
        Dictionary<string, EmployeeEntity> existing = await _db.Employees
            .Include(e => e.StatusChanges)
            .Include(e => e.Salaries)
            .Include(e => e.DailyRates)
            .Include(e => e.Timesheets)
            .Where(e => ids.Contains(e.StaffId))
            .AsSplitQuery()
            .ToDictionaryAsync(e => e.StaffId);
        Dictionary<string, DepartmentEntity> departments = await _db.Departments
            .ToDictionaryAsync(d => d.Name);

        int added = 0, statusChanges = 0, payChanges = 0, timesheets = 0;
        List<string> rejected = [.. batch.Rejected];
        foreach (Employee employee in batch.Employees)
        {
            bool isNew = !existing.TryGetValue(employee.StaffId,
                out EmployeeEntity? row);
            if (row is null)
            {
                row = new EmployeeEntity
                {
                    StaffId = employee.StaffId,
                    Kind = employee.Kind,
                };
                _db.Employees.Add(row);
                added++;
            }
            else if (row.Kind != employee.Kind)
            {
                rejected.Add($"{employee.StaffId}: is {row.Kind} in the " +
                    $"database, {employee.Kind} in the file");
                continue;
            }
            row.Name = employee.Name;
            row.Department = Department(departments, employee.Department);
            row.HireDate = employee.HireDate;
            row.ExitDate = employee.ExitDate;
            row.AnnualRent = employee.AnnualRent;

            if (UpdateStatus(row, employee.Status, period))
            {
                statusChanges++;
            }
            // A new person's first pay row is not a "change"
            if (employee is SalariedEmployee salaried
                && UpdateSalary(row, salaried, period) && !isNew)
            {
                payChanges++;
            }
            if (employee is DailyPaidEmployee daily)
            {
                if (UpdateDailyRate(row, daily, period) && !isNew)
                {
                    payChanges++;
                }
                if (UpdateTimesheet(row, daily, period))
                {
                    timesheets++;
                }
            }
        }

        // Ask the change tracker which employees really changed, then save
        // every change - inserts and updates - in one transaction.
        int updated = _db.ChangeTracker.Entries<EmployeeEntity>()
            .Count(e => e.State == EntityState.Modified);
        await _db.SaveChangesAsync();
        return new ImportSummary(added, updated, statusChanges, payChanges,
            timesheets, rejected);
    }

    private DepartmentEntity Department(
        Dictionary<string, DepartmentEntity> departments, string name)
    {
        if (!departments.TryGetValue(name, out DepartmentEntity? department))
        {
            department = new DepartmentEntity { Name = name };
            _db.Departments.Add(department);
            departments.Add(name, department);
        }
        return department;
    }

    // Leaving is ExitDate, not a status row. Otherwise: a new row when the
    // status in force on the last day of the month is different.
    private static bool UpdateStatus(EmployeeEntity row,
        EmploymentStatus status, PayPeriod period)
    {
        if (status == EmploymentStatus.Exited)
        {
            return false;
        }
        StatusChangeEntity? latest = row.StatusChanges
            .Where(s => s.EffectiveFrom <= period.End)
            .MaxBy(s => s.EffectiveFrom);
        string current = latest?.Status ?? nameof(EmploymentStatus.Active);
        if (current == status.ToString())
        {
            return false;
        }
        if (latest?.EffectiveFrom == period.Start)
        {
            latest.Status = status.ToString();   // this month again: correct it
        }
        else
        {
            row.StatusChanges.Add(new StatusChangeEntity
            {
                EffectiveFrom = period.Start,
                Status = status.ToString(),
            });
        }
        return true;
    }

    // A raise is a new row. The first row starts on the hire date, or on the
    // 1st of the month for someone not yet started (so importing that month
    // again finds it).
    private static bool UpdateSalary(EmployeeEntity row, SalariedEmployee pay,
        PayPeriod period)
    {
        SalaryEntity? latest = row.Salaries
            .Where(s => s.EffectiveFrom <= period.End)
            .MaxBy(s => s.EffectiveFrom);
        if (latest is not null && latest.Basic == pay.Basic
            && latest.Housing == pay.Housing
            && latest.Transport == pay.Transport && latest.Other == pay.Other
            && latest.JoinsNhf == pay.JoinsNhf)
        {
            return false;
        }
        if (latest is null || latest.EffectiveFrom != period.Start)
        {
            latest = new SalaryEntity
            {
                EffectiveFrom = latest is null ? FirstDay(pay, period)
                    : period.Start,
            };
            row.Salaries.Add(latest);
        }
        latest.Basic = pay.Basic;
        latest.Housing = pay.Housing;
        latest.Transport = pay.Transport;
        latest.Other = pay.Other;
        latest.JoinsNhf = pay.JoinsNhf;
        return true;
    }

    private static bool UpdateDailyRate(EmployeeEntity row,
        DailyPaidEmployee pay, PayPeriod period)
    {
        DailyRateEntity? latest = row.DailyRates
            .Where(r => r.EffectiveFrom <= period.End)
            .MaxBy(r => r.EffectiveFrom);
        if (latest?.DailyRate == pay.DailyRate)
        {
            return false;
        }
        if (latest is null || latest.EffectiveFrom != period.Start)
        {
            latest = new DailyRateEntity
            {
                EffectiveFrom = latest is null ? FirstDay(pay, period)
                    : period.Start,
            };
            row.DailyRates.Add(latest);
        }
        latest.DailyRate = pay.DailyRate;
        return true;
    }

    private static DateOnly FirstDay(Employee employee, PayPeriod period) =>
        employee.HireDate < period.Start ? employee.HireDate : period.Start;

    private static bool UpdateTimesheet(EmployeeEntity row,
        DailyPaidEmployee pay, PayPeriod period)
    {
        TimesheetEntity? sheet = row.Timesheets
            .SingleOrDefault(t => t.PeriodStart == period.Start);
        if (sheet?.DaysWorked == pay.DaysWorked)
        {
            return false;
        }
        if (sheet is null)
        {
            sheet = new TimesheetEntity { PeriodStart = period.Start };
            row.Timesheets.Add(sheet);
        }
        sheet.DaysWorked = (byte)pay.DaysWorked;
        return true;
    }
}
