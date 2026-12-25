namespace Payroll.Domain;

// A port: what the application needs from wherever finished months are kept.
// Week 4's IRunHistory, plus the questions the web app and the console ask.
// Payroll.Data answers it with SQL Server; nothing here says how.
public interface IPayRunStore : IRunHistory
{
    Task<bool> IsPaidAsync(PayPeriod period);

    // One month, or null if it has not been paid.
    Task<RunSummary?> LoadAsync(PayPeriod period);

    // Every paid month's totals, oldest first.
    Task<List<MonthTotals>> MonthTotalsAsync();

    // One month's totals, or null if it has not been paid.
    Task<MonthTotals?> MonthTotalsAsync(PayPeriod period);
}
