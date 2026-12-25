using Payroll.Domain;

namespace Payroll.Mvc.Models;

// What the home page shows. A view model is shaped for ONE view: the
// controller fills it, the view only reads it.
public sealed class HomeViewModel
{
    public required string Employer { get; init; }
    public required int Employees { get; init; }
    public required int Departments { get; init; }
    public bool SeesRuns { get; init; }            // Week 11: Payroll only
    public MonthTotals? LatestRun { get; init; }   // null: nothing paid yet
}
