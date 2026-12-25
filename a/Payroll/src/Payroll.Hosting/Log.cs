using Microsoft.Extensions.Logging;
using Payroll.Domain;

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

    // Week 11 Track A: accounts. The account id, never the user name or
    // the password; a failed sign-in says nothing about who tried.
    [LoggerMessage(EventId = 107, Level = LogLevel.Information,
        Message = "Account {AccountId} signed in")]
    public static partial void SignedIn(ILogger logger, string accountId);

    [LoggerMessage(EventId = 108, Level = LogLevel.Warning,
        Message = "A sign-in failed")]
    public static partial void SignInFailed(ILogger logger);

    [LoggerMessage(EventId = 110, Level = LogLevel.Information,
        Message = "Account {AccountId} added, role {Role}")]
    public static partial void AccountAdded(ILogger logger, string accountId,
        string role);

    [LoggerMessage(EventId = 111, Level = LogLevel.Information,
        Message = "Account {AccountId} removed")]
    public static partial void AccountRemoved(ILogger logger,
        string accountId);

    [LoggerMessage(EventId = 112, Level = LogLevel.Information,
        Message = "Account {AccountId} unlocked")]
    public static partial void AccountUnlocked(ILogger logger,
        string accountId);

    // Week 13: documents and e-mail. The file's name is not logged (it may
    // hold somebody's name), and neither is an e-mail address.
    [LoggerMessage(EventId = 113, Level = LogLevel.Information,
        Message = "Employee {StaffId}: document {DocumentId} added, {Kind}")]
    public static partial void DocumentAdded(ILogger logger, string staffId,
        int documentId, DocumentKind kind);

    [LoggerMessage(EventId = 114, Level = LogLevel.Warning,
        Message = "Employee {StaffId}: a document was refused, {Reason}")]
    public static partial void DocumentRefused(ILogger logger,
        string staffId, string reason);

    [LoggerMessage(EventId = 115, Level = LogLevel.Information,
        Message = "Employee {StaffId}: document {DocumentId} deleted")]
    public static partial void DocumentDeleted(ILogger logger,
        string staffId, int documentId);

    [LoggerMessage(EventId = 116, Level = LogLevel.Information,
        Message = "Payslips for {Month}: {Sent} sent, {NoAddress} without " +
            "an address, {Failed} failed")]
    public static partial void PayslipsSent(ILogger logger, string month,
        int sent, int noAddress, int failed);

    [LoggerMessage(EventId = 117, Level = LogLevel.Warning,
        Message = "Payslip of {StaffId} for {Month} not sent: {Reason}")]
    public static partial void PayslipNotSent(ILogger logger, string staffId,
        string month, string reason);
}
