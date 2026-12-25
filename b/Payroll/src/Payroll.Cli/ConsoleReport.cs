using Payroll.Domain;

namespace Payroll.Cli;

// The console version of IPayrollReport: Week 2's register, plus a Type column.
public sealed class ConsoleReport : IPayrollReport
{
    public void Write(PayrollResult r)
    {
        Console.WriteLine($"Payroll register: {r.Period} ({r.Period.Days} days)");
        Console.WriteLine();
        Console.WriteLine($"{"Staff",-6} {"Name",-15} {"Type",-8} {"Days",4} " +
            $"{"Gross",13} {"PAYE",12} {"Net",13}");
        foreach (Payslip p in r.Payslips)
        {
            Console.WriteLine($"{p.Employee.StaffId,-6} {p.Employee.Name,-15} " +
                $"{p.Employee.Kind,-8} {p.Days,4} {p.Gross,13:N2} {p.Paye,12:N2} " +
                $"{p.Net,13:N2}");
        }
        RunTotals t = r.Totals;
        Console.WriteLine();
        Console.WriteLine($"Paid this month: {t.People} people, gross {t.Gross:N2}");
        Console.WriteLine($"  PAYE to the state tax office      {t.Paye,16:N2}");
        Console.WriteLine($"  Pension to PFAs (8% + 10%)        " +
            $"{t.Pension + t.EmployerPension,16:N2}");
        Console.WriteLine($"  NHF to FMBN                       {t.Nhf,16:N2}");
        Console.WriteLine($"  Net pay to banks                  {t.Net,16:N2}");
        List("Not paid this month", r.NotPaid);
        List("Rejected rows - fix them in the file", r.Rejected);
    }

    private static void List(string title, List<string> items)
    {
        if (items.Count == 0)
        {
            return;
        }
        Console.WriteLine();
        Console.WriteLine($"{title} ({items.Count})");
        foreach (string item in items)
        {
            Console.WriteLine($"  {item}");
        }
    }
}
