using Payroll.Domain;

namespace Payroll.Storage;

// Turns file records into Employee objects and back. Building through the
// constructors and status methods means every rule from Week 3 still runs,
// whichever file the data came from.
public static class EmployeeMapper
{
    public static EmployeeRecord ToRecord(Employee employee) => employee switch
    {
        SalariedEmployee s => new SalariedRecord(s.StaffId, s.Name, s.Department,
            s.Status, s.HireDate, s.ExitDate, s.AnnualRent, s.Basic, s.Housing,
            s.Transport, s.Other, s.JoinsNhf),
        DailyPaidEmployee d => new DailyPaidRecord(d.StaffId, d.Name,
            d.Department, d.Status, d.HireDate, d.ExitDate, d.AnnualRent,
            d.DailyRate, d.DaysWorked),
        _ => throw new NotSupportedException(
            $"No record type for {employee.GetType().Name}"),
    };

    public static Result<Employee> ToDomain(EmployeeRecord record)
    {
        bool exited = record.Status == EmploymentStatus.Exited;
        if (exited != (record.ExitDate is not null))
        {
            return Result<Employee>.Failure("employee.status",
                "status Exited and an exit date go together");
        }
        try
        {
            Employee employee = record switch
            {
                SalariedRecord s => new SalariedEmployee(s.StaffId, s.Name,
                    s.Department, s.HireDate, s.AnnualRent, s.Basic, s.Housing,
                    s.Transport, s.Other, s.JoinsNhf),
                DailyPaidRecord d => new DailyPaidEmployee(d.StaffId, d.Name,
                    d.Department, d.HireDate, d.AnnualRent, d.DailyRate,
                    d.DaysWorked),
                _ => throw new NotSupportedException(
                    $"No employee type for {record.GetType().Name}"),
            };
            ApplyStatus(employee, record.Status, record.ExitDate);
            return Result<Employee>.Success(employee);
        }
        catch (ArgumentException ex) when (ex.ParamName is not null)
        {
            // The Employee classes refused a value: an expected problem with
            // the data, so it becomes a failed Result for this one record.
            return Result<Employee>.Failure("employee.invalid",
                $"{ex.ParamName} is not valid");
        }
    }

    // Status changes go through the class's own methods, never a setter.
    private static void ApplyStatus(Employee e, EmploymentStatus status,
        DateOnly? exitDate)
    {
        switch (status)
        {
            case EmploymentStatus.OnLeave:
                e.StartLeave();
                break;
            case EmploymentStatus.Suspended:
                e.Suspend();
                break;
            case EmploymentStatus.Exited:
                e.RecordExit(exitDate!.Value);
                break;
        }
    }
}
