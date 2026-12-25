namespace Payroll.Domain;

// Somewhere a finished run goes: the console today, a web page in Week 9.
public interface IPayrollReport
{
    void Write(PayrollResult result);
}
