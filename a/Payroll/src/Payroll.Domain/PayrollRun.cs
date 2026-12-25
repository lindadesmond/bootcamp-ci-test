namespace Payroll.Domain;

// One month's payroll from start to finish. It only knows the three
// interfaces and the calculator it is given - never files or the console.
public sealed class PayrollRun
{
    private readonly IEmployeeSource _source;
    private readonly PayrollCalculator _calculator;
    private readonly IPayrollReport _report;

    public PayrollRun(IEmployeeSource source, PayrollCalculator calculator,
        IPayrollReport report)
    {
        _source = source;
        _calculator = calculator;
        _report = report;
    }

    public async Task<PayrollResult> RunAsync(PayPeriod period)
    {
        EmployeeBatch batch = await _source.LoadAsync();
        List<Payslip> payslips = [];
        List<string> notPaid = [];
        foreach (Employee employee in batch.Employees)
        {
            string? reason = employee.SkipReason(period);
            if (reason is not null)
            {
                notPaid.Add($"{employee}: {reason}");
                continue;
            }
            payslips.Add(_calculator.Calculate(employee, period));
        }
        PayrollResult result = new(period, payslips, notPaid, batch.Rejected,
            Totals(payslips));
        _report.Write(result);
        return result;
    }

    public static RunTotals Totals(List<Payslip> payslips)
    {
        decimal gross = 0m, pension = 0m, employer = 0m;
        decimal nhf = 0m, paye = 0m, net = 0m;
        foreach (Payslip p in payslips)
        {
            gross += p.Gross;
            pension += p.Pension;
            employer += p.EmployerPension;
            nhf += p.Nhf;
            paye += p.Paye;
            net += p.Net;
        }
        return new RunTotals(payslips.Count, gross, pension, employer, nhf, paye,
            net);
    }
}
