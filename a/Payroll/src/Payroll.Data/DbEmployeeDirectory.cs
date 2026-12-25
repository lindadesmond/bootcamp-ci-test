using Microsoft.EntityFrameworkCore;
using Payroll.Domain;

namespace Payroll.Data;

// The adapter behind the IEmployeeDirectory port (Week 9). Read-only, so
// every query is AsNoTracking and Select picks only the columns it needs.
// Every value goes to SQL Server as a parameter - never pasted into the SQL.
internal sealed class DbEmployeeDirectory : IEmployeeDirectory
{
    private readonly PayrollDbContext _db;

    public DbEmployeeDirectory(PayrollDbContext db)
    {
        _db = db;
    }

    public Task<List<string>> DepartmentsAsync() =>
        _db.Departments.AsNoTracking().OrderBy(d => d.Name)
            .Select(d => d.Name).ToListAsync();

    public async Task<Page<EmployeeSummary>> SearchAsync(EmployeeSearch search,
        CancellationToken cancellationToken = default)
    {
        IQueryable<EmployeeEntity> query = _db.Employees.AsNoTracking();
        if (search.Department is string department)
        {
            query = query.Where(e => e.Department.Name == department);
        }
        if (search.Text is string text)
        {
            // Part of the name, or the start of the staff id. EF Core sends
            // LIKE with the text as a parameter (escaping % and _ for us).
            query = query.Where(e => e.Name.Contains(text)
                || e.StaffId.StartsWith(text));
        }

        // Two queries: how many match, then just this page of them. One after
        // the other: a DbContext does one thing at a time
        int total = await query.CountAsync(cancellationToken);
        List<EmployeeSummary> items = await Sorted(query, search)
            .ThenBy(e => e.StaffId)
            .Skip((search.Page - 1) * search.PageSize)
            .Take(search.PageSize)
            .Select(e => new EmployeeSummary(
                e.StaffId,
                e.Name,
                e.Department.Name,
                e.Kind,
                e.ExitDate != null
                    ? "Exited"
                    : e.StatusChanges
                        .OrderByDescending(s => s.EffectiveFrom)
                        .Select(s => s.Status)
                        .FirstOrDefault() ?? "Active",
                e.HireDate))
            .ToListAsync(cancellationToken);
        return new Page<EmployeeSummary>(items, search.Page, search.PageSize,
            total);
    }

    // Week 12: the chosen column. The caller adds ThenBy(StaffId): without a
    // unique last column, equal rows may change places between two queries
    // and a person is on page 1 AND page 2.
    private static IOrderedQueryable<EmployeeEntity> Sorted(
        IQueryable<EmployeeEntity> query, EmployeeSearch search) =>
        (search.Sort, search.Descending) switch
        {
            (EmployeeSort.StaffId, false) => query.OrderBy(e => e.StaffId),
            (EmployeeSort.StaffId, true) =>
                query.OrderByDescending(e => e.StaffId),
            (EmployeeSort.Department, false) =>
                query.OrderBy(e => e.Department.Name),
            (EmployeeSort.Department, true) =>
                query.OrderByDescending(e => e.Department.Name),
            (EmployeeSort.HireDate, false) => query.OrderBy(e => e.HireDate),
            (EmployeeSort.HireDate, true) =>
                query.OrderByDescending(e => e.HireDate),
            (_, true) => query.OrderByDescending(e => e.Name),
            _ => query.OrderBy(e => e.Name),
        };

    public async Task<EmployeeProfile?> FindAsync(string staffId)
    {
        var row = await _db.Employees
            .AsNoTracking()
            .Where(e => e.StaffId == staffId)
            .Select(e => new
            {
                e.StaffId,
                e.Name,
                Department = e.Department.Name,
                e.Kind,
                Status = e.ExitDate != null
                    ? "Exited"
                    : e.StatusChanges
                        .OrderByDescending(s => s.EffectiveFrom)
                        .Select(s => s.Status)
                        .FirstOrDefault() ?? "Active",
                e.HireDate,
                e.ExitDate,
                e.AnnualRent,
                e.Email,
                // The LATEST pay row: a raise is a new row (Week 5)
                Salary = e.Salaries
                    .OrderByDescending(s => s.EffectiveFrom)
                    .FirstOrDefault(),
                DailyRate = e.DailyRates
                    .OrderByDescending(r => r.EffectiveFrom)
                    .FirstOrDefault(),
            })
            .SingleOrDefaultAsync();
        if (row is null)
        {
            return null;
        }
        return new EmployeeProfile(row.StaffId, row.Name, row.Department,
            row.Kind, row.Status, row.HireDate, row.ExitDate, row.AnnualRent,
            row.Salary is { } s
                ? new SalaryDetails(s.EffectiveFrom, s.Basic, s.Housing,
                    s.Transport, s.Other, s.JoinsNhf)
                : null,
            row.DailyRate is { } r
                ? new DailyRateDetails(r.EffectiveFrom, r.DailyRate)
                : null,
            row.Email);
    }

    public async Task<List<PayslipHistoryLine>> PayslipsAsync(string staffId)
    {
        var rows = await _db.Payslips
            .AsNoTracking()
            .Where(p => p.StaffId == staffId)
            .OrderBy(p => p.PayRun.PeriodStart)
            .Select(p => new
            {
                p.PayRun.PeriodStart,
                Department = p.Department.Name,
                p.Days,
                p.Gross,
                p.Pension,
                p.Nhf,
                p.Paye,
                p.Net,
                p.EmployerPension,
            })
            .ToListAsync();
        // The month as text is made here, in C#: "yyyy-MM" has no SQL
        // translation
        return rows.Select(p => new PayslipHistoryLine(
            p.PeriodStart.ToString("yyyy-MM"), p.Department, p.Days, p.Gross,
            p.Pension, p.Nhf, p.Paye, p.Net, p.EmployerPension)).ToList();
    }
}
