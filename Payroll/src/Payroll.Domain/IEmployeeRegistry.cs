namespace Payroll.Domain;

// A port (Week 9 Track B): CHANGING the employee records - adding someone,
// correcting their details, recording that they left. Nothing is ever
// deleted: payslips point at the person, and the law expects pay records to
// be kept. Payroll.Data answers it with SQL Server.
public interface IEmployeeRegistry
{
    Task<bool> ExistsAsync(string staffId);

    Task<bool> DepartmentExistsAsync(string department);

    // The last day of the latest paid month, or null if nothing is paid yet
    Task<DateOnly?> LastPaidDayAsync();

    Task AddAsync(NewEmployee employee);

    Task UpdateAsync(string staffId, EmployeeChanges changes);

    Task RecordExitAsync(string staffId, DateOnly lastDay);
}

// Someone joining. Salaried staff have Salary; casual staff have DailyRate.
public record NewEmployee(
    string StaffId,
    string Name,
    string Department,
    string Kind,
    DateOnly HireDate,
    decimal AnnualRent,
    SalaryDetails? Salary,
    decimal? DailyRate,
    string? Email = null);

// What may be corrected after someone has joined. Pay is not here: a raise
// is a new pay row from a date (Week 5), not a correction.
// Week 13: Email, where the payslips go (null: no address).
public record EmployeeChanges(string Name, string Department,
    decimal AnnualRent, string? Email);
