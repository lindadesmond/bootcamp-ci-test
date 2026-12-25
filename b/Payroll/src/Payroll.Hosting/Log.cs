using Microsoft.Extensions.Logging;

namespace Payroll.Hosting;

// Every message PayrollService logs. [LoggerMessage] makes the compiler
// write each method: the template is parsed once, and Month, People ... stay
// separate values a log search can filter on. Counts and totals only - a log
// must never hold a name or one person's pay.
internal static partial class Log
{
    [LoggerMessage(EventId = 100, Level = LogLevel.Information,
        Message = "Imported {Month}: {NewEmployees} new, {UpdatedEmployees} " +
            "updated, {Rejected} rows rejected")]
    public static partial void Imported(ILogger logger, string month,
        int newEmployees, int updatedEmployees, int rejected);

    [LoggerMessage(EventId = 101, Level = LogLevel.Information,
        Message = "Paid {Month}: {People} people, net pay {NetPay}")]
    public static partial void Paid(ILogger logger, string month, int people,
        decimal netPay);

    [LoggerMessage(EventId = 102, Level = LogLevel.Warning,
        Message = "Not paying {Month}: it has already been paid")]
    public static partial void AlreadyPaid(ILogger logger, string month);

    [LoggerMessage(EventId = 103, Level = LogLevel.Information,
        Message = "Compared {Month}: {Payslips} payslips, {Differences} " +
            "differences")]
    public static partial void Compared(ILogger logger, string month,
        int payslips, int differences);

    // Week 9 Track B: changes to the employee records. The staff id says
    // who; the name and pay stay out of the log.
    [LoggerMessage(EventId = 104, Level = LogLevel.Information,
        Message = "Employee {StaffId} added: {Kind}, {Department}")]
    public static partial void EmployeeAdded(ILogger logger, string staffId,
        string kind, string department);

    [LoggerMessage(EventId = 105, Level = LogLevel.Information,
        Message = "Employee {StaffId} updated")]
    public static partial void EmployeeUpdated(ILogger logger, string staffId);

    [LoggerMessage(EventId = 106, Level = LogLevel.Information,
        Message = "Employee {StaffId} left on {LastDay}")]
    public static partial void EmployeeExited(ILogger logger, string staffId,
        DateOnly lastDay);

    // Week 10 Track B: accounts. The account id, never the user name or
    // the password; a failed sign-in says nothing about who tried.
    [LoggerMessage(EventId = 107, Level = LogLevel.Information,
        Message = "Account {AccountId} signed in")]
    public static partial void SignedIn(ILogger logger, string accountId);

    [LoggerMessage(EventId = 108, Level = LogLevel.Warning,
        Message = "A sign-in failed")]
    public static partial void SignInFailed(ILogger logger);

    [LoggerMessage(EventId = 109, Level = LogLevel.Warning,
        Message = "A used refresh token came back for account {AccountId}: " +
            "all its tokens are cancelled")]
    public static partial void RefreshTokenReused(ILogger logger,
        string accountId);

    [LoggerMessage(EventId = 110, Level = LogLevel.Information,
        Message = "Account {AccountId} added, role {Role}")]
    public static partial void AccountAdded(ILogger logger, string accountId,
        string role);
}
