namespace Payroll.Domain;

// What one import changed, for the console to print.
public record ImportSummary(
    int NewEmployees,
    int UpdatedEmployees,
    int StatusChanges,
    int PayChanges,
    int Timesheets,
    List<string> Rejected);
