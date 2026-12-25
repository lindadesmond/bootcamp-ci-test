using Microsoft.EntityFrameworkCore;
using Payroll.Domain;

namespace Payroll.Data;

// The employees for one month, read from the database: Week 4's
// IEmployeeSource, so PayrollRun works with it unchanged. Each row comes back
// with the status, pay and timesheet in force that month, and becomes a real
// Employee through its constructor - so every Week 3 rule still runs.
internal sealed class DbEmployeeSource : IEmployeeSource
{
    private readonly PayrollDbContext _db;
    private readonly PayPeriod _period;

    public DbEmployeeSource(PayrollDbContext db, PayPeriod period)
    {
        _db = db;
        _period = period;
    }

    public async Task<EmployeeBatch> LoadAsync()
    {
        DateOnly start = _period.Start;
        DateOnly end = _period.End;

        // ONE query. Select picks only the columns needed; the "latest row on
        // or before the last day" lookups become subqueries inside it.
        // AsNoTracking: we only read, so EF Core need not watch for changes.
        List<Row> rows = await _db.Employees
            .AsNoTracking()
            .Where(e => e.HireDate <= end
                && (e.ExitDate == null || e.ExitDate >= start))
            .OrderBy(e => e.StaffId)
            .Select(e => new Row(
                e.StaffId,
                e.Name,
                e.Department.Name,
                e.Kind,
                e.HireDate,
                e.ExitDate,
                e.AnnualRent,
                e.StatusChanges
                    .Where(s => s.EffectiveFrom <= end)
                    .OrderByDescending(s => s.EffectiveFrom)
                    .Select(s => s.Status)
                    .FirstOrDefault(),
                e.Salaries
                    .Where(s => s.EffectiveFrom <= end)
                    .OrderByDescending(s => s.EffectiveFrom)
                    .FirstOrDefault(),
                e.DailyRates
                    .Where(r => r.EffectiveFrom <= end)
                    .OrderByDescending(r => r.EffectiveFrom)
                    .Select(r => (decimal?)r.DailyRate)
                    .FirstOrDefault(),
                e.Timesheets
                    .Where(t => t.PeriodStart == start)
                    .Select(t => (int?)t.DaysWorked)
                    .FirstOrDefault()))
            .ToListAsync();

        List<Employee> employees = [];
        List<string> rejected = [];
        foreach (Row row in rows)
        {
            bool suspended = row.Status == nameof(EmploymentStatus.Suspended);
            Employee employee;
            if (row.Kind == "Salaried" && row.Salary is SalaryEntity pay)
            {
                employee = new SalariedEmployee(row.StaffId, row.Name,
                    row.Department, row.HireDate, row.AnnualRent, pay.Basic,
                    pay.Housing, pay.Transport, pay.Other, pay.JoinsNhf);
            }
            else if (row.Kind == "Daily" && row.DailyRate is decimal rate
                && (row.DaysWorked is not null || suspended))
            {
                employee = new DailyPaidEmployee(row.StaffId, row.Name,
                    row.Department, row.HireDate, row.AnnualRent, rate,
                    row.DaysWorked ?? 0);
            }
            else
            {
                rejected.Add(row.Kind == "Daily" && row.DailyRate is not null
                    ? $"{row.StaffId}: no timesheet for {_period.Key}"
                    : $"{row.StaffId}: no pay on record for {_period.Key}");
                continue;
            }
            ApplyStatus(employee, row.Status, row.ExitDate);
            employees.Add(employee);
        }
        return new EmployeeBatch(employees, rejected);
    }

    // Status changes go through the class's own methods (Week 3). Someone
    // suspended that month is not paid, whatever their exit date says.
    private static void ApplyStatus(Employee employee, string? status,
        DateOnly? exitDate)
    {
        switch (status)
        {
            case nameof(EmploymentStatus.Suspended):
                employee.Suspend();
                return;
            case nameof(EmploymentStatus.OnLeave):
                employee.StartLeave();
                break;
        }
        if (exitDate is DateOnly lastDay)
        {
            employee.RecordExit(lastDay);
        }
    }

    // One person, with the rows in force that month (null: none on record)
    private sealed record Row(string StaffId, string Name, string Department,
        string Kind, DateOnly HireDate, DateOnly? ExitDate, decimal AnnualRent,
        string? Status, SalaryEntity? Salary, decimal? DailyRate,
        int? DaysWorked);
}
