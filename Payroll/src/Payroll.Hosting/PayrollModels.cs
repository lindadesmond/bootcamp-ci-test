using Payroll.Domain;

namespace Payroll.Hosting;

// What PayrollService hands back: plain records, ready to print or to send
// as JSON. Totals only - no names, no individual pay. (MonthTotals moved to
// Payroll.Domain in Week 8: the IPayRunStore port hands it back.)
public record RunDetails(MonthTotals Totals,
    IReadOnlyList<DepartmentCost> Departments);

// Week 12: one month for the dashboard, and the month before it (null for
// the first)
public record MonthDashboard(
    List<string> Months,
    MonthTotals Totals,
    MonthTotals? Previous,
    List<DepartmentCost> Departments,
    List<PayslipLine> Payslips);

public record Comparison(string Month, int Payslips, List<string> Differences)
{
    public bool Agree => Differences.Count == 0;
}
