namespace Payroll.Domain;

public enum EmploymentStatus
{
    Active,
    OnLeave,    // paid leave
    Suspended,  // without pay
    Exited,     // has left; ExitDate holds the last day
}
