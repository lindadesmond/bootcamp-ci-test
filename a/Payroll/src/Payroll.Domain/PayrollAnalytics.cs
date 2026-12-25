namespace Payroll.Domain;

public record DepartmentCost(string Department, int People, decimal Gross,
    decimal Paye, decimal EmployerCost);

public record MonthCost(PayPeriod Period, int People, decimal EmployerCost,
    decimal? Change);

public record StaffMovements(List<string> Joined, List<string> Left);

// Questions management asks about saved payroll runs, answered with LINQ.
// The employer's cost of a payslip is its gross pay plus employer pension.
public static class PayrollAnalytics
{
    // One line per department, most expensive first.
    public static List<DepartmentCost> CostByDepartment(RunSummary run) =>
        run.Payslips
            .GroupBy(p => p.Department)
            .Select(g => new DepartmentCost(
                g.Key,
                g.Count(),
                g.Sum(p => p.Gross),
                g.Sum(p => p.Paye),
                g.Sum(p => p.Gross + p.EmployerPension)))
            .OrderByDescending(d => d.EmployerCost)
            .ThenBy(d => d.Department)
            .ToList();

    // The highest net pay first; equal pay in staff-id order.
    public static List<PayslipLine> TopEarners(RunSummary run, int count) =>
        run.Payslips
            .OrderByDescending(p => p.Net)
            .ThenBy(p => p.StaffId)
            .Take(count)
            .ToList();

    // Paid this month but no PAYE (minimum wage or 0% band).
    public static List<string> NoPaye(RunSummary run) =>
        run.Payslips
            .Where(p => p.Paye == 0m)
            .Select(p => p.StaffId)
            .Order()
            .ToList();

    // Who is paid in `after` but was not in `before`, and the reverse.
    public static StaffMovements Movements(RunSummary before, RunSummary after)
    {
        HashSet<string> was = before.Payslips.Select(p => p.StaffId).ToHashSet();
        HashSet<string> now = after.Payslips.Select(p => p.StaffId).ToHashSet();
        List<string> joined = now.Where(id => !was.Contains(id)).Order().ToList();
        List<string> left = was.Except(now).Order().ToList();
        return new StaffMovements(joined, left);
    }

    // Each month's cost, oldest first, with the change from the month before.
    public static List<MonthCost> MonthlyCost(List<RunSummary> runs)
    {
        List<MonthCost> months = [];
        decimal? previous = null;
        foreach (RunSummary run in runs.OrderBy(r => r.Period.Start))
        {
            decimal cost = run.Payslips.Sum(p => p.Gross + p.EmployerPension);
            months.Add(new MonthCost(run.Period, run.Payslips.Count, cost,
                cost - previous));
            previous = cost;
        }
        return months;
    }
}
