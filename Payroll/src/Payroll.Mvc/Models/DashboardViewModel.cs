using System.Globalization;
using Payroll.Domain;
using Payroll.Hosting;

namespace Payroll.Mvc.Models;

// The dashboard for one month (Week 12): cards, bars and payslips. All the
// arithmetic is here, where a check can reach it; the view only shows it.
public sealed class DashboardViewModel
{
    public required string Month { get; init; }
    public required List<string> Months { get; init; }
    public required List<StatCard> Cards { get; init; }
    public required List<DepartmentBar> Bars { get; init; }
    public required List<PayslipLine> Payslips { get; init; }

    public static DashboardViewModel From(MonthDashboard d) => new()
    {
        Month = d.Totals.Month,
        Months = d.Months,
        Cards =
        [
            new("People paid", $"{d.Totals.People}",
                Change(d.Totals.People, d.Previous?.People)),
            new("Net to banks", Naira.Format(d.Totals.Net),
                Change(d.Totals.Net, d.Previous?.Net)),
            new("PAYE", Naira.Format(d.Totals.Paye),
                Change(d.Totals.Paye, d.Previous?.Paye)),
            new("Employer cost", Naira.Format(d.Totals.EmployerCost),
                Change(d.Totals.EmployerCost, d.Previous?.EmployerCost)),
        ],
        Bars = d.Departments
            .Select(c => new DepartmentBar(c.Department, c.EmployerCost,
                Share(c.EmployerCost, d.Totals.EmployerCost)))
            .ToList(),
        Payslips = d.Payslips,
    };

    // "+4.2% on last month"; null when there is nothing to compare with
    public static string? Change(decimal now, decimal? before) =>
        before is null or 0
            ? null
            : ((now - before.Value) / before.Value * 100).ToString(
                "+0.0;-0.0;0.0", CultureInfo.InvariantCulture)
                + "% on last month";

    // A part of the whole, in percent, with one decimal
    public static decimal Share(decimal part, decimal whole) =>
        whole == 0 ? 0 : Math.Round(part / whole * 100, 1,
            MidpointRounding.AwayFromZero);
}

public record StatCard(string Label, string Value, string? Change);

public record DepartmentBar(string Department, decimal Cost, decimal Percent)
{
    // For CSS and aria: always a point, never a comma, in any culture
    public string PercentText =>
        Percent.ToString("0.0", CultureInfo.InvariantCulture);
}
