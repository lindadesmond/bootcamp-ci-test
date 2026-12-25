using Payroll.Domain;

namespace Payroll.Data;

// Entities: plain classes shaped like the tables, one object per row. EF Core
// fills them from the database and saves their changes back. They hold data,
// not rules - the rules stay in Payroll.Domain, and DbEmployeeSource builds
// real Employee objects from these (like Week 4's records and mapper).
// The table design is Week 5's; PayrollDbContext and the Configurations
// folder tell EF Core the keys, types and constraints.

public class DepartmentEntity
{
    public int DepartmentId { get; set; }
    public string Name { get; set; } = "";
    public List<EmployeeEntity> Employees { get; set; } = [];
}

public class EmployeeEntity
{
    public string StaffId { get; set; } = "";
    public string Name { get; set; } = "";
    public int DepartmentId { get; set; }
    public DepartmentEntity Department { get; set; } = null!;
    public string Kind { get; set; } = "";       // "Salaried" or "Daily"
    public DateOnly HireDate { get; set; }
    public DateOnly? ExitDate { get; set; }       // null: still here
    public decimal AnnualRent { get; set; }
    public string? Email { get; set; }            // Week 13; null: none

    // Navigation properties: the rows in other tables that belong to this one
    public List<StatusChangeEntity> StatusChanges { get; set; } = [];
    public List<SalaryEntity> Salaries { get; set; } = [];
    public List<DailyRateEntity> DailyRates { get; set; } = [];
    public List<TimesheetEntity> Timesheets { get; set; } = [];
}

// Active, OnLeave or Suspended from a date. Leaving is ExitDate, not a status.
public class StatusChangeEntity
{
    public string StaffId { get; set; } = "";
    public DateOnly EffectiveFrom { get; set; }
    public string Status { get; set; } = "";
    public EmployeeEntity Employee { get; set; } = null!;
}

// Salaried pay, one row per change: a raise is a NEW row.
public class SalaryEntity
{
    public string StaffId { get; set; } = "";
    public string Kind { get; set; } = "Salaried";
    public DateOnly EffectiveFrom { get; set; }
    public decimal Basic { get; set; }
    public decimal Housing { get; set; }
    public decimal Transport { get; set; }
    public decimal Other { get; set; }
    public bool JoinsNhf { get; set; }
    public EmployeeEntity Employee { get; set; } = null!;
}

public class DailyRateEntity
{
    public string StaffId { get; set; } = "";
    public string Kind { get; set; } = "Daily";
    public DateOnly EffectiveFrom { get; set; }
    public decimal DailyRate { get; set; }
    public EmployeeEntity Employee { get; set; } = null!;
}

// Days on a casual worker's timesheet, one row per month.
public class TimesheetEntity
{
    public string StaffId { get; set; } = "";
    public string Kind { get; set; } = "Daily";
    public DateOnly PeriodStart { get; set; }
    public byte DaysWorked { get; set; }
    public EmployeeEntity Employee { get; set; } = null!;
}

public class PayrollRulesEntity
{
    public DateOnly EffectiveFrom { get; set; }
    public decimal PensionRate { get; set; }
    public decimal EmployerPensionRate { get; set; }
    public decimal NhfRate { get; set; }
    public decimal RentReliefRate { get; set; }
    public decimal RentReliefCap { get; set; }
    public decimal MinimumWage { get; set; }
    public List<TaxBandEntity> TaxBands { get; set; } = [];
}

public class TaxBandEntity
{
    public DateOnly EffectiveFrom { get; set; }
    public byte BandNo { get; set; }
    public decimal FromAmount { get; set; }
    public decimal? ToAmount { get; set; }        // null: no upper limit
    public decimal Rate { get; set; }
}

public class PayRunEntity
{
    public int PayRunId { get; set; }
    public DateOnly PeriodStart { get; set; }
    public DateTime RunAt { get; set; }           // filled in by SQL Server
    public string RunBy { get; set; } = "";       // filled in by SQL Server
    public List<PayslipEntity> Payslips { get; set; } = [];
}

public class PayslipEntity
{
    public int PayRunId { get; set; }
    public PayRunEntity PayRun { get; set; } = null!;
    public string StaffId { get; set; } = "";
    public EmployeeEntity Employee { get; set; } = null!;
    public int DepartmentId { get; set; }
    public DepartmentEntity Department { get; set; } = null!;
    public byte Days { get; set; }
    public decimal Gross { get; set; }
    public decimal Pension { get; set; }
    public decimal Nhf { get; set; }
    public decimal Paye { get; set; }
    public decimal Net { get; set; }              // computed by SQL Server
    public decimal EmployerPension { get; set; }
}

// Week 13: one uploaded file. The file is in a folder, as StoredName.
public class EmployeeDocumentEntity
{
    public int DocumentId { get; set; }
    public string StaffId { get; set; } = "";
    public EmployeeEntity Employee { get; set; } = null!;
    public DocumentKind Kind { get; set; }        // kept as text
    public string FileName { get; set; } = "";
    public string StoredName { get; set; } = "";
    public string ContentType { get; set; } = "";
    public long Length { get; set; }
    public DateTime UploadedAt { get; set; }
    public string UploadedBy { get; set; } = "";
}

// Week 13: this payslip was e-mailed. The key is the payslip's own key, so
// there can be only one row for each.
public class PayslipEmailEntity
{
    public int PayRunId { get; set; }
    public string StaffId { get; set; } = "";
    public PayslipEntity Payslip { get; set; } = null!;
    public DateTime SentAt { get; set; }
}

// One row of the view vw_PayRunTotals (Week 5). A view has no key, and EF
// Core only reads it.
public class PayRunTotalsView
{
    public DateOnly PeriodStart { get; set; }
    public int People { get; set; }
    public decimal Gross { get; set; }
    public decimal Paye { get; set; }
    public decimal Pension { get; set; }
    public decimal Nhf { get; set; }
    public decimal Net { get; set; }
    public decimal EmployerCost { get; set; }
}
