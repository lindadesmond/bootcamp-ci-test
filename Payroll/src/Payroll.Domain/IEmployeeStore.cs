namespace Payroll.Domain;

// A port: where the employees are kept. ForMonth gives Week 4's
// IEmployeeSource for one month, so PayrollRun works with it unchanged.
public interface IEmployeeStore
{
    IEmployeeSource ForMonth(PayPeriod period);

    // Brings one month's batch (read from CSV files) into the store.
    Task<ImportSummary> ImportAsync(EmployeeBatch batch, PayPeriod period);
}
