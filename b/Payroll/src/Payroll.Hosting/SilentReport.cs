using Payroll.Domain;

namespace Payroll.Hosting;

// A report that prints nothing: for working out a month only to compare it.
public sealed class SilentReport : IPayrollReport
{
    public void Write(PayrollResult result)
    {
    }
}
