using System.Text.RegularExpressions;

namespace Payroll.Domain;

// What the directory hands back: plain records, ready for a view model or a
// DTO. Status is "Active", "OnLeave", "Suspended" or "Exited".

public record EmployeeSummary(
    string StaffId,
    string Name,
    string Department,
    string Kind,
    string Status,
    DateOnly HireDate);

public record EmployeeProfile(
    string StaffId,
    string Name,
    string Department,
    string Kind,
    string Status,
    DateOnly HireDate,
    DateOnly? ExitDate,
    decimal AnnualRent,
    SalaryDetails? Salary,          // salaried staff: the pay in force now
    DailyRateDetails? DailyRate,    // casual staff: the rate in force now
    string? Email = null);          // Week 13: where payslips are sent

public record SalaryDetails(
    DateOnly EffectiveFrom,
    decimal Basic,
    decimal Housing,
    decimal Transport,
    decimal Other,
    bool JoinsNhf)
{
    public decimal Monthly => Basic + Housing + Transport + Other;
}

public record DailyRateDetails(DateOnly EffectiveFrom, decimal Rate);

// One payslip from a paid month, for one person
public record PayslipHistoryLine(
    string Month,
    string Department,
    int Days,
    decimal Gross,
    decimal Pension,
    decimal Nhf,
    decimal Paye,
    decimal Net,
    decimal EmployerPension);

// One page of a longer list. PageNumber counts from 1.
public record Page<T>(List<T> Items, int PageNumber, int PageSize,
    int TotalCount)
{
    public int TotalPages => (TotalCount + PageSize - 1) / PageSize;
    public bool HasPrevious => PageNumber > 1;
    public bool HasNext => PageNumber < TotalPages;
}

// The columns a list can be ordered by (Week 12). An enum, not a text: there
// is no way to ask for a column we did not think of.
public enum EmployeeSort
{
    Name,
    StaffId,
    Department,
    HireDate,
}

// What someone asked the directory for. Create is the only way to make one,
// and it refuses what makes no sense, so every EmployeeSearch is valid.
public sealed record EmployeeSearch
{
    public const int DefaultPageSize = 10;
    public const int MaxPageSize = 50;
    public const int MaxTextLength = 50;

    private EmployeeSearch(string? department, string? text, int page,
        int pageSize, EmployeeSort sort, bool descending)
    {
        Department = department;
        Text = text;
        Page = page;
        PageSize = pageSize;
        Sort = sort;
        Descending = descending;
    }

    public string? Department { get; }   // null: every department
    public string? Text { get; }         // null: everyone
    public int Page { get; }
    public int PageSize { get; }
    public EmployeeSort Sort { get; }
    public bool Descending { get; }

    public static Result<EmployeeSearch> Create(string? department,
        string? text, int page = 1, int pageSize = DefaultPageSize,
        EmployeeSort sort = EmployeeSort.Name, bool descending = false)
    {
        if (page < 1)
        {
            return Result<EmployeeSearch>.Failure("search.page",
                "page must be 1 or more");
        }
        if (pageSize < 1 || pageSize > MaxPageSize)
        {
            return Result<EmployeeSearch>.Failure("search.pageSize",
                $"pageSize must be from 1 to {MaxPageSize}");
        }
        text = Blank(text);
        if (text?.Length > MaxTextLength)
        {
            return Result<EmployeeSearch>.Failure("search.text",
                $"search text must be {MaxTextLength} characters or fewer");
        }
        return Result<EmployeeSearch>.Success(
            new EmployeeSearch(Blank(department), text, page, pageSize,
                sort, descending));
    }

    // "" and "   " mean "not given"
    private static string? Blank(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}

// Staff ids look like SF001 (salaried) or CW001 (casual): two capital
// letters, three digits - the database's CK_Employees_StaffId says the same.
public static partial class StaffId
{
    public static bool IsValid(string? text) =>
        text is not null && Pattern().IsMatch(text);

    [GeneratedRegex("^[A-Z]{2}[0-9]{3}$")]
    private static partial Regex Pattern();
}
