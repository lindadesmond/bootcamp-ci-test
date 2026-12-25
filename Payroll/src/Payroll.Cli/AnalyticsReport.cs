using Payroll.Domain;

namespace Payroll.Cli;

// Prints what PayrollAnalytics works out from the saved months.
public static class AnalyticsReport
{
    public static void Write(List<RunSummary> runs)
    {
        if (runs.Count == 0)
        {
            Console.WriteLine("No saved runs.");
            return;
        }
        List<MonthCost> months = PayrollAnalytics.MonthlyCost(runs);
        RunSummary latest = runs.OrderBy(r => r.Period.Start).Last();
        Console.WriteLine($"Payroll history: {months.Count} months, " +
            $"{months[0].Period} to {latest.Period}");

        Console.WriteLine();
        Console.WriteLine($"{"Month",-15} {"People",6} {"Employer cost",16} " +
            $"{"Change",15}");
        foreach (MonthCost m in months)
        {
            string change = m.Change is decimal c ? c.ToString("+#,##0.00;-#,##0.00")
                : "";
            Console.WriteLine($"{m.Period,-15} {m.People,6} {m.EmployerCost,16:N2} " +
                $"{change,15}");
        }

        Console.WriteLine();
        Console.WriteLine($"{latest.Period} by department");
        Console.WriteLine($"{"Department",-11} {"People",6} {"Gross",15} " +
            $"{"PAYE",13} {"Employer cost",15}");
        foreach (DepartmentCost d in PayrollAnalytics.CostByDepartment(latest))
        {
            Console.WriteLine($"{d.Department,-11} {d.People,6} {d.Gross,15:N2} " +
                $"{d.Paye,13:N2} {d.EmployerCost,15:N2}");
        }

        Console.WriteLine();
        Console.WriteLine($"Top 3 by net pay, {latest.Period}");
        foreach (PayslipLine p in PayrollAnalytics.TopEarners(latest, 3))
        {
            Console.WriteLine($"  {p.StaffId,-6} {p.Name,-15} {p.Net,15:N2}");
        }

        List<string> noPaye = PayrollAnalytics.NoPaye(latest);
        Console.WriteLine();
        Console.WriteLine($"Paid but no PAYE, {latest.Period} ({noPaye.Count}): " +
            string.Join(", ", noPaye));

        Console.WriteLine();
        Console.WriteLine("Changes in who is paid");
        List<RunSummary> ordered = runs.OrderBy(r => r.Period.Start).ToList();
        for (int i = 1; i < ordered.Count; i++)
        {
            StaffMovements m = PayrollAnalytics.Movements(ordered[i - 1], ordered[i]);
            Console.WriteLine($"  {ordered[i].Period}:");
            Console.WriteLine($"    newly paid  {Names(m.Joined)}");
            Console.WriteLine($"    not paid    {Names(m.Left)}");
        }
    }

    private static string Names(List<string> ids) =>
        ids.Count == 0 ? "-" : string.Join(", ", ids);
}
