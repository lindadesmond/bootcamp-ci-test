namespace Payroll.Domain;

// A port: a second, independent way to work out a month's payslips (Week 5's
// stored procedure), so the C# calculator can be checked against it.
public interface IPayslipCrossCheck
{
    Task<List<PayslipLine>> TryMonthAsync(PayPeriod period);
}
