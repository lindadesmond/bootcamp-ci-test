namespace Payroll.Hosting;

// The three roles (Week 10 Track B), and what each may do:
//   HR        add people, correct their details, record that they left
//   Payroll   read payslips and pay runs
//   Employee  read their OWN payslips, nobody else's
public static class PayrollRoles
{
    public const string HR = "HR";
    public const string Payroll = "Payroll";
    public const string Employee = "Employee";

    public static readonly string[] All = [HR, Payroll, Employee];

    // The claim in an employee's token that says whose payslips are theirs
    public const string StaffIdClaim = "staff_id";
}
