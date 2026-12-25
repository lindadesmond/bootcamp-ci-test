using Payroll.Domain;

namespace Payroll.Web.Contracts;

// Mapping by hand: one small method per direction. Plain C#, so the compiler
// checks every field, a debugger can step through it, and nothing is copied
// by accident (a mapping library copies matching names - including ones you
// did not mean to publish).
public static class EmployeeMappings
{
    public const string Root = "/api/employees";

    // ---- out: domain records -> DTOs ----

    public static EmployeeListItemDto ToListItem(this EmployeeSummary e) =>
        new(e.StaffId, e.Name, e.Department, e.Kind, e.Status, e.HireDate,
            $"{Root}/{e.StaffId}");

    public static EmployeeDto ToDto(this EmployeeProfile p) =>
        new(p.StaffId, p.Name, p.Department, p.Kind, p.Status, p.HireDate,
            p.ExitDate, p.AnnualRent, p.ToPay(),
            new EmployeeLinksDto($"{Root}/{p.StaffId}",
                $"{Root}/{p.StaffId}/payslips"));

    public static PayslipDto ToDto(this PayslipHistoryLine line) =>
        new(line.Month, line.Days, line.Gross, line.Pension, line.Nhf,
            line.Paye, line.Net);

    // A page of the list; Previous and Next keep the same filters
    public static PagedResponse<EmployeeListItemDto> ToResponse(
        this Page<EmployeeSummary> page, EmployeeQuery query)
    {
        string? Link(int number) =>
            number < 1 || number > page.TotalPages ? null : Root + "?" +
            string.Join('&', new[]
            {
                query.Department is { Length: > 0 } d
                    ? $"department={Uri.EscapeDataString(d)}" : null,
                query.Search is { Length: > 0 } s
                    ? $"search={Uri.EscapeDataString(s)}" : null,
                $"page={number}",
                $"pageSize={page.PageSize}",
            }.Where(p => p is not null));

        return new PagedResponse<EmployeeListItemDto>(
            page.Items.Select(e => e.ToListItem()).ToList(),
            page.PageNumber, page.PageSize, page.TotalCount, page.TotalPages,
            Link(page.PageNumber - 1), Link(page.PageNumber + 1));
    }

    private static PayDto? ToPay(this EmployeeProfile p) => p switch
    {
        { Salary: { } s } => new PayDto("monthly", s.Monthly, s.EffectiveFrom,
            s.JoinsNhf),
        { DailyRate: { } d } => new PayDto("daily", d.Rate, d.EffectiveFrom,
            null),
        _ => null,
    };

    // ---- in: requests -> domain records ----
    // Only called after validation, so the required values are there

    public static NewEmployee ToNewEmployee(this CreateEmployeeRequest r) =>
        new(r.StaffId!, r.Name!.Trim(), r.Department!.Trim(), r.Kind!,
            r.HireDate!.Value, r.AnnualRent,
            r.Salary is { } s
                ? new SalaryDetails(r.HireDate.Value, s.Basic, s.Housing,
                    s.Transport, s.Other, s.JoinsNhf)
                : null,
            r.DailyRate);

    public static EmployeeChanges ToChanges(this UpdateEmployeeRequest r) =>
        new(r.Name!.Trim(), r.Department!.Trim(), r.AnnualRent!.Value);
}
