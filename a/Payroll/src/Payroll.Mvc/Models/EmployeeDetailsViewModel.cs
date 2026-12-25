using Payroll.Domain;

namespace Payroll.Mvc.Models;

// One person's page: who they are, their pay now, and their payslips
public sealed class EmployeeDetailsViewModel
{
    public required EmployeeProfile Profile { get; init; }

    // Null: the person looking may not see payslips
    public required List<PayslipHistoryLine>? Payslips { get; init; }

    // What the person looking may do (Week 11)
    public bool CanChange { get; init; }        // Edit, Record leaving
    public bool LinkMonths { get; init; }       // each month -> its pay run

    public decimal TotalGross => Payslips?.Sum(p => p.Gross) ?? 0;
    public decimal TotalPaye => Payslips?.Sum(p => p.Paye) ?? 0;
    public decimal TotalNet => Payslips?.Sum(p => p.Net) ?? 0;

    // "Salaried: ₦420,000.00 a month" or "Casual: ₦6,500.00 a day"
    public string PayText => Profile switch
    {
        { Salary: { } s } => $"{Naira.Format(s.Monthly)} a month " +
            $"(from {s.EffectiveFrom:d MMM yyyy})",
        { DailyRate: { } d } => $"{Naira.Format(d.Rate)} a day " +
            $"(from {d.EffectiveFrom:d MMM yyyy})",
        _ => "no pay on record",
    };
}
