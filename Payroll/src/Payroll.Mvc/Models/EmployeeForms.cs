using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.Rendering;
using Payroll.Domain;

namespace Payroll.Mvc.Models;

// Week 10 Track A: what the FORMS post. Model binding fills these from the
// form fields by name (asp-for writes name="Name", and so on). Only these
// properties can be set from outside: there is no Status here, so a posted
// "Status=Exited" is simply ignored (no over-posting). The attributes are
// checked twice: in the browser (jQuery unobtrusive validation reads the
// data-val-* attributes the tag helpers write) and on the server
// (ModelState) - the server check is the one that counts.

// The fields the Add and Edit forms share (the _EmployeeFields partial)
public abstract class EmployeeFieldsForm
{
    [Required, StringLength(100, MinimumLength = 2)]
    public string? Name { get; set; }

    [Required(ErrorMessage = "Choose a department")]
    public string? Department { get; set; }

    [Display(Name = "Annual rent (₦)")]
    [Range(0, 100_000_000)]
    public decimal AnnualRent { get; set; }

    // Week 13: where payslips are sent. Not required: some people have none
    [Display(Name = "E-mail address")]
    [EmailAddress, StringLength(Domain.EmailAddress.MaxLength)]
    public string? Email { get; set; }

    // For the drop-down only: never bound from the form
    [BindNever]
    public List<SelectListItem> Departments { get; set; } = [];

    // An empty box means "no address": null, not ""
    protected string? CleanEmail =>
        string.IsNullOrWhiteSpace(Email) ? null : Email.Trim();
}

public sealed class NewEmployeeForm : EmployeeFieldsForm, IValidatableObject
{
    [Display(Name = "Staff id")]
    [Required]
    [RegularExpression("^[A-Z]{2}[0-9]{3}$",
        ErrorMessage = "Two capital letters and three digits, like SF015")]
    // Asked while typing: /employees/staff-id-free?StaffId=SF015
    [Remote("StaffIdFree", "Employees")]
    public string? StaffId { get; set; }

    [Required(ErrorMessage = "Choose salaried or daily-paid")]
    [RegularExpression("^(Salaried|Daily)$",
        ErrorMessage = "Choose salaried or daily-paid")]
    public string? Kind { get; set; }

    // DataType.Date: the tag helper writes <input type="date">, so the
    // browser shows a date picker and posts yyyy-MM-dd
    [Display(Name = "Hire date")]
    [Required, DataType(DataType.Date)]
    public DateOnly? HireDate { get; set; }

    // Salaried staff: monthly amounts
    [Display(Name = "Basic (₦ a month)")]
    [Range(1, 100_000_000)]
    public decimal? Basic { get; set; }

    [Display(Name = "Housing")]
    [Range(0, 100_000_000)]
    public decimal? Housing { get; set; }

    [Display(Name = "Transport")]
    [Range(0, 100_000_000)]
    public decimal? Transport { get; set; }

    [Display(Name = "Other")]
    [Range(0, 100_000_000)]
    public decimal? Other { get; set; }

    [Display(Name = "Joins the National Housing Fund")]
    public bool JoinsNhf { get; set; }

    // Daily-paid staff
    [Display(Name = "Daily rate (₦)")]
    [Range(1, 1_000_000)]
    public decimal? DailyRate { get; set; }

    // A rule across fields: runs on the server, after the attributes pass
    public IEnumerable<ValidationResult> Validate(ValidationContext context)
    {
        if (Kind == "Salaried" && Basic is null)
        {
            yield return new ValidationResult(
                "Salaried staff need a basic monthly pay", [nameof(Basic)]);
        }
        if (Kind == "Salaried" && DailyRate is not null)
        {
            yield return new ValidationResult(
                "Salaried staff have no daily rate", [nameof(DailyRate)]);
        }
        if (Kind == "Daily" && DailyRate is null)
        {
            yield return new ValidationResult(
                "Daily-paid staff need a daily rate", [nameof(DailyRate)]);
        }
        if (Kind == "Daily" && (Basic ?? Housing ?? Transport ?? Other)
            is not null)
        {
            yield return new ValidationResult(
                "Daily-paid staff have no monthly pay", [nameof(Basic)]);
        }
    }

    // Form -> the domain's record (called only when ModelState is valid)
    public NewEmployee ToNewEmployee() =>
        new(StaffId!, Name!.Trim(), Department!, Kind!, HireDate!.Value,
            AnnualRent,
            Kind == "Salaried"
                ? new SalaryDetails(HireDate.Value, Basic!.Value,
                    Housing ?? 0m, Transport ?? 0m, Other ?? 0m, JoinsNhf)
                : null,
            Kind == "Daily" ? DailyRate : null,
            CleanEmail);
}

public sealed class EditEmployeeForm : EmployeeFieldsForm
{
    // From the URL, shown on the page; not a form field
    [BindNever]
    public string StaffId { get; set; } = "";

    public static EditEmployeeForm From(EmployeeProfile p) => new()
    {
        StaffId = p.StaffId,
        Name = p.Name,
        Department = p.Department,
        AnnualRent = p.AnnualRent,
        Email = p.Email,
    };

    public EmployeeChanges ToChanges() =>
        new(Name!.Trim(), Department!, AnnualRent, CleanEmail);
}

// The "record that someone left" confirmation page
public sealed class LeaveForm
{
    [BindNever]
    public string StaffId { get; set; } = "";

    [BindNever]
    public string Name { get; set; } = "";

    [Display(Name = "Last day worked")]
    [Required, DataType(DataType.Date)]
    public DateOnly? LastDay { get; set; }
}
