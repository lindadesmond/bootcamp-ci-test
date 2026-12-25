using System.Text.Json.Serialization;
using Payroll.Domain;

namespace Payroll.Storage;

// DTOs ("data transfer objects"): plain records shaped like the file, with
// no rules. JSON reads and writes these; EmployeeMapper turns them into real
// Employee objects and back. The "kind" property says which record a JSON
// object is, so one list can hold both kinds of employee.
[JsonPolymorphic(TypeDiscriminatorPropertyName = "kind")]
[JsonDerivedType(typeof(SalariedRecord), "salaried")]
[JsonDerivedType(typeof(DailyPaidRecord), "daily")]
public abstract record EmployeeRecord(
    string StaffId,
    string Name,
    string Department,
    EmploymentStatus Status,
    DateOnly HireDate,
    DateOnly? ExitDate,
    decimal AnnualRent);

public sealed record SalariedRecord(
    string StaffId, string Name, string Department, EmploymentStatus Status,
    DateOnly HireDate, DateOnly? ExitDate, decimal AnnualRent,
    decimal Basic, decimal Housing, decimal Transport, decimal Other,
    bool JoinsNhf)
    : EmployeeRecord(StaffId, Name, Department, Status, HireDate, ExitDate,
        AnnualRent);

public sealed record DailyPaidRecord(
    string StaffId, string Name, string Department, EmploymentStatus Status,
    DateOnly HireDate, DateOnly? ExitDate, decimal AnnualRent,
    decimal DailyRate, int DaysWorked)
    : EmployeeRecord(StaffId, Name, Department, Status, HireDate, ExitDate,
        AnnualRent);
