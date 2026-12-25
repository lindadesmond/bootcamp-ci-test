namespace Payroll.Domain;

// What every employee has, whatever way they are paid. "abstract": you cannot
// create a plain Employee, only a SalariedEmployee or a DailyPaidEmployee.
public abstract class Employee
{
    protected Employee(string staffId, string name, string department,
        DateOnly hireDate, decimal annualRent)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(staffId);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentException.ThrowIfNullOrWhiteSpace(department);
        ArgumentOutOfRangeException.ThrowIfNegative(annualRent);
        StaffId = staffId;
        Name = name;
        Department = department;
        HireDate = hireDate;
        AnnualRent = annualRent;
        Status = EmploymentStatus.Active;
    }

    public string StaffId { get; }
    public string Name { get; }
    public string Department { get; }
    public DateOnly HireDate { get; }
    public decimal AnnualRent { get; }

    // Anyone may read these; only the methods below may change them.
    public EmploymentStatus Status { get; private set; }
    public DateOnly? ExitDate { get; private set; }

    // "Salaried" or "Daily": each subclass must say which it is.
    public abstract string Kind { get; }

    // Each subclass decides how its pay for a period is made up.
    public abstract Earnings EarningsFor(PayPeriod period);

    public void StartLeave()
    {
        RefuseIfExited();
        Status = EmploymentStatus.OnLeave;
    }

    public void Suspend()
    {
        RefuseIfExited();
        Status = EmploymentStatus.Suspended;
    }

    public void ReturnToWork()
    {
        RefuseIfExited();
        Status = EmploymentStatus.Active;
    }

    public void RecordExit(DateOnly lastDay)
    {
        RefuseIfExited();
        if (lastDay < HireDate)
        {
            throw new ArgumentOutOfRangeException(nameof(lastDay),
                $"{StaffId}: exit date is before hire date");
        }
        ExitDate = lastDay;
        Status = EmploymentStatus.Exited;
    }

    // Why this employee gets nothing this period, or null when they are paid.
    public string? SkipReason(PayPeriod period) => Status switch
    {
        EmploymentStatus.Suspended => "suspended without pay",
        _ when HireDate > period.End => $"starts on {HireDate:yyyy-MM-dd}",
        _ when ExitDate < period.Start => $"left on {ExitDate:yyyy-MM-dd}",
        _ => null,
    };

    // Calendar days in the period on which the person was employed.
    // "protected": the subclasses may call it; other code may not.
    protected int DaysEmployed(PayPeriod period)
    {
        DateOnly from = HireDate > period.Start ? HireDate : period.Start;
        DateOnly to = period.End;
        if (ExitDate is DateOnly exit && exit < period.End)
        {
            to = exit;
        }
        return to < from ? 0 : to.DayNumber - from.DayNumber + 1;
    }

    public override string ToString() => $"{StaffId} {Name}";

    private void RefuseIfExited()
    {
        if (Status == EmploymentStatus.Exited)
        {
            throw new InvalidOperationException($"{StaffId} has already left");
        }
    }
}
