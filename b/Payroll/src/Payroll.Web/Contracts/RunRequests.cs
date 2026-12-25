using System.ComponentModel.DataAnnotations;

namespace Payroll.Web.Contracts;

// POST /api/runs (Week 13): pay one month
public record CreateRunRequest(
    [Required]
    [RegularExpression("^[0-9]{4}-(0[1-9]|1[0-2])$",
        ErrorMessage = "Month must look like 2027-04")]
    string? Month,
    [Required, MaxLength(500)]
    List<TimesheetRequest>? Timesheets);

public record TimesheetRequest(
    [Required, StringLength(5, MinimumLength = 5)]
    string? StaffId,
    [Required, Range(0, 31)]
    int? DaysWorked);
