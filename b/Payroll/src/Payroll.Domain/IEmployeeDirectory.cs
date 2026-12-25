namespace Payroll.Domain;

// A port (Week 9): employees for PEOPLE to look at - a directory, not a pay
// run. The pages (Track A) and the REST API (Track B) ask it; Payroll.Data
// answers it with SQL Server. Read-only: nothing here changes a row.
public interface IEmployeeDirectory
{
    // Every department's name, A to Z
    Task<List<string>> DepartmentsAsync();

    // One page of the employees that match, ordered by name
    Task<Page<EmployeeSummary>> SearchAsync(EmployeeSearch search);

    // One person, or null if there is no such staff id
    Task<EmployeeProfile?> FindAsync(string staffId);

    // The person's payslips from the paid months, oldest first
    Task<List<PayslipHistoryLine>> PayslipsAsync(string staffId);
}
