using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Payroll.Domain;

namespace Payroll.Data;

// The adapter behind the IEmployeeRegistry port (Week 9 Track B). The
// application has already checked the rules (EmployeeService); this class
// only saves. Each method is one SaveChanges: one transaction.
internal sealed class DbEmployeeRegistry : IEmployeeRegistry
{
    private const int DuplicateKey = 2627;   // SQL Server's error number

    private readonly PayrollDbContext _db;

    public DbEmployeeRegistry(PayrollDbContext db)
    {
        _db = db;
    }

    public Task<bool> ExistsAsync(string staffId) =>
        _db.Employees.AnyAsync(e => e.StaffId == staffId);

    public Task<bool> DepartmentExistsAsync(string department) =>
        _db.Departments.AnyAsync(d => d.Name == department);

    public async Task<DateOnly?> LastPaidDayAsync()
    {
        DateOnly? start = await _db.PayRuns
            .MaxAsync(r => (DateOnly?)r.PeriodStart);
        return start?.AddMonths(1).AddDays(-1);
    }

    public async Task AddAsync(NewEmployee employee)
    {
        EmployeeEntity row = new()
        {
            StaffId = employee.StaffId,
            Name = employee.Name,
            Department = await _db.Departments
                .SingleAsync(d => d.Name == employee.Department),
            Kind = employee.Kind,
            HireDate = employee.HireDate,
            AnnualRent = employee.AnnualRent,
            Email = employee.Email,
        };
        // The first pay row starts on the hire date
        if (employee.Salary is SalaryDetails s)
        {
            row.Salaries.Add(new SalaryEntity
            {
                EffectiveFrom = employee.HireDate,
                Basic = s.Basic,
                Housing = s.Housing,
                Transport = s.Transport,
                Other = s.Other,
                JoinsNhf = s.JoinsNhf,
            });
        }
        if (employee.DailyRate is decimal rate)
        {
            row.DailyRates.Add(new DailyRateEntity
            {
                EffectiveFrom = employee.HireDate,
                DailyRate = rate,
            });
        }
        _db.Employees.Add(row);
        try
        {
            await _db.SaveChangesAsync();
        }
        catch (DbUpdateException ex)
            when (ex.InnerException is SqlException { Number: DuplicateKey })
        {
            // Two requests added the same staff id at the same moment: the
            // primary key refused the second. The web app answers 409.
            throw new PayrollDataException($"employee {employee.StaffId}",
                "that staff id was added by someone else just now");
        }
    }

    public async Task UpdateAsync(string staffId, EmployeeChanges changes)
    {
        // Tracked: EF Core sees which columns changed and updates only those
        EmployeeEntity row = await _db.Employees
            .SingleAsync(e => e.StaffId == staffId);
        row.Name = changes.Name;
        row.Department = await _db.Departments
            .SingleAsync(d => d.Name == changes.Department);
        row.AnnualRent = changes.AnnualRent;
        row.Email = changes.Email;
        await _db.SaveChangesAsync();
    }

    public async Task RecordExitAsync(string staffId, DateOnly lastDay)
    {
        EmployeeEntity row = await _db.Employees
            .SingleAsync(e => e.StaffId == staffId);
        row.ExitDate = lastDay;
        await _db.SaveChangesAsync();
    }
}
