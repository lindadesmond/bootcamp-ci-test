namespace Payroll.Domain;

// Figures that many people look at and that seldom change (Week 14): the
// paid months' totals, the cost of each department, the departments, the
// number of employees. Whoever answers may keep them for a while. That is
// why nothing here is about ONE person: no payslip, no name, no salary.
// Read-only lists: everybody gets the same list, so nobody may change it.
public interface IPayrollFigures
{
    // Every paid month's totals, oldest first
    Task<IReadOnlyList<MonthTotals>> MonthsAsync();

    // The cost of each department; null when that month is not paid
    Task<IReadOnlyList<DepartmentCost>?> CostsAsync(PayPeriod period);

    Task<IReadOnlyList<string>> DepartmentsAsync();

    // Everybody on record, those who left too
    Task<int> EmployeeCountAsync();

    // "It has changed": ask again next time
    void ForgetRuns();
    void ForgetStaff();
}
