using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;

namespace Payroll.Web.Contracts;

// What callers SEND. The attributes are checked by AddValidation's endpoint
// filter before the endpoint runs: a request that breaks one gets 400 with
// every problem listed, and the endpoint is never called.

public record CreateEmployeeRequest(
    [Required]
    [RegularExpression("^[A-Z]{2}[0-9]{3}$",
        ErrorMessage = "StaffId must be two capital letters and three digits")]
    string? StaffId,
    [Required, StringLength(100, MinimumLength = 2)]
    string? Name,
    [Required, StringLength(50)]
    string? Department,
    [Required]
    [RegularExpression("^(Salaried|Daily)$",
        ErrorMessage = "Kind must be Salaried or Daily")]
    string? Kind,
    [Required]
    DateOnly? HireDate,
    [Range(0, 100_000_000)]
    decimal AnnualRent,
    SalaryRequest? Salary,
    [Range(1, 1_000_000)]
    decimal? DailyRate) : IValidatableObject
{
    // A rule that needs two fields at once: checked after the attributes
    public IEnumerable<ValidationResult> Validate(ValidationContext context)
    {
        if (Kind == "Salaried" && (Salary is null || DailyRate is not null))
        {
            yield return new ValidationResult(
                "Salaried staff need a Salary and no DailyRate",
                [nameof(Salary)]);
        }
        if (Kind == "Daily" && (DailyRate is null || Salary is not null))
        {
            yield return new ValidationResult(
                "Daily-paid staff need a DailyRate and no Salary",
                [nameof(DailyRate)]);
        }
    }
}

public record SalaryRequest(
    [Range(1, 100_000_000)] decimal Basic,
    [Range(0, 100_000_000)] decimal Housing,
    [Range(0, 100_000_000)] decimal Transport,
    [Range(0, 100_000_000)] decimal Other,
    bool JoinsNhf);

// PUT replaces every field it covers, so all of them are required
public record UpdateEmployeeRequest(
    [Required, StringLength(100, MinimumLength = 2)]
    string? Name,
    [Required, StringLength(50)]
    string? Department,
    [Required, Range(0, 100_000_000)]
    decimal? AnnualRent);

// The list's query string: ?department=Sales&search=ade&page=2&pageSize=5
// (FromQuery's Name keeps the query string in lower case, like the JSON)
public record EmployeeQuery(
    [FromQuery(Name = "department")] string? Department,
    [FromQuery(Name = "search"), StringLength(50)] string? Search,
    [FromQuery(Name = "page"), Range(1, 10_000)] int Page = 1,
    [FromQuery(Name = "pageSize"), Range(1, 50)] int PageSize = 10);
