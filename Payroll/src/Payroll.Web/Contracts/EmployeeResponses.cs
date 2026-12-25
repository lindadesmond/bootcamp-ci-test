namespace Payroll.Web.Contracts;

// DTOs (data transfer objects): the shapes the API PROMISES its callers.
// They are not the domain records and not the EF Core entities - those can
// change without breaking anyone's app, because EmployeeMappings decides
// what goes out. Each DTO carries only what a caller needs.

// One line of the list
public record EmployeeListItemDto(
    string StaffId,
    string Name,
    string Department,
    string Kind,
    string Status,
    DateOnly HireDate,
    string Href);                 // where the full record is

// One person in full
public record EmployeeDto(
    string StaffId,
    string Name,
    string Department,
    string Kind,
    string Status,
    DateOnly HireDate,
    DateOnly? ExitDate,
    decimal AnnualRent,
    PayDto? Pay,
    EmployeeLinksDto Links);

// Pay flattened to one shape for both kinds: Basis is "monthly" or "daily"
public record PayDto(
    string Basis,
    decimal Amount,
    DateOnly EffectiveFrom,
    bool? JoinsNhf);              // null for casual staff

public record EmployeeLinksDto(string Self, string Payslips);

// One payslip. Employer pension is the company's cost, not the employee's
// pay: it is left out on purpose.
public record PayslipDto(
    string Month,
    int Days,
    decimal Gross,
    decimal Pension,
    decimal Nhf,
    decimal Paye,
    decimal Net);

// One page of a list, with links to the pages either side (null at the ends)
public record PagedResponse<T>(
    List<T> Items,
    int Page,
    int PageSize,
    int TotalCount,
    int TotalPages,
    string? Previous,
    string? Next);
