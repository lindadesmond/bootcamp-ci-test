using Payroll.Domain;

namespace Payroll.Hosting;

// What PayrollService hands back: plain records, ready to print or to send
// as JSON. Totals only - no names, no individual pay. (MonthTotals moved to
// Payroll.Domain in Week 8: the IPayRunStore port hands it back.)
public record RunDetails(MonthTotals Totals, List<DepartmentCost> Departments);

public record Comparison(string Month, int Payslips, List<string> Differences)
{
    public bool Agree => Differences.Count == 0;
}
