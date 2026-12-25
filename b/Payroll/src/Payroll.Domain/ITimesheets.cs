namespace Payroll.Domain;

// A port (Week 13 Track B): the days casual staff worked, month by month.
// Payroll.Data answers it with SQL Server.
public interface ITimesheets
{
    // The casual staff who need a timesheet to be paid for this month
    Task<List<CasualWorker>> WorkersAsync(PayPeriod period);

    // Writes the month's timesheets; one that is there already is replaced
    Task SaveAsync(PayPeriod period, IReadOnlyDictionary<string, int> days);
}

public record CasualWorker(string StaffId, string Name, string Department);
