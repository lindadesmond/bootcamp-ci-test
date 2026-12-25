using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Payroll.Data;

// The session with the database: one DbSet per table. A DbContext is cheap to
// make and meant to be short-lived - create one, do a piece of work, dispose
// it (await using).
public class PayrollDbContext : DbContext
{
    public PayrollDbContext(DbContextOptions<PayrollDbContext> options)
        : base(options)
    {
    }

    public DbSet<DepartmentEntity> Departments => Set<DepartmentEntity>();
    public DbSet<EmployeeEntity> Employees => Set<EmployeeEntity>();
    public DbSet<StatusChangeEntity> StatusChanges => Set<StatusChangeEntity>();
    public DbSet<SalaryEntity> Salaries => Set<SalaryEntity>();
    public DbSet<DailyRateEntity> DailyRates => Set<DailyRateEntity>();
    public DbSet<TimesheetEntity> Timesheets => Set<TimesheetEntity>();
    public DbSet<PayrollRulesEntity> PayrollRules => Set<PayrollRulesEntity>();
    public DbSet<TaxBandEntity> TaxBands => Set<TaxBandEntity>();
    public DbSet<PayRunEntity> PayRuns => Set<PayRunEntity>();
    public DbSet<PayslipEntity> Payslips => Set<PayslipEntity>();
    public DbSet<EmployeeDocumentEntity> EmployeeDocuments =>
        Set<EmployeeDocumentEntity>();
    public DbSet<PayslipEmailEntity> PayslipEmails =>
        Set<PayslipEmailEntity>();
    public DbSet<PayRunTotalsView> PayRunTotals => Set<PayRunTotalsView>();

    // The one place that says "SQL Server": the program and the checks both
    // call it. Level 150 = SQL Server 2019, so EF Core only writes SQL that
    // 2019 and every later version understand.
    // (Interceptors watch every command sent: the checks count queries.)
    // (Week 7: AddDbContext calls Configure; the checks call Options.)
    public static DbContextOptionsBuilder Configure(
        DbContextOptionsBuilder builder, string connectionString) =>
        builder.UseSqlServer(connectionString,
            sql => sql.UseCompatibilityLevel(150));

    public static DbContextOptions<PayrollDbContext> Options(
        string connectionString, params IInterceptor[] interceptors)
    {
        DbContextOptionsBuilder<PayrollDbContext> builder = new();
        Configure(builder, connectionString).AddInterceptors(interceptors);
        return builder.Options;
    }

    // The Fluent API: each IEntityTypeConfiguration class in the
    // Configurations folder describes one table.
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(PayrollDbContext)
            .Assembly);
    }

    // Conventions: every decimal is a DECIMAL(12, 2) and every string a
    // VARCHAR(10) (staff ids, kinds, statuses) unless a configuration says
    // otherwise - instead of repeating it on 30 properties.
    protected override void ConfigureConventions(
        ModelConfigurationBuilder configurationBuilder)
    {
        configurationBuilder.Properties<decimal>().HavePrecision(12, 2);
        configurationBuilder.Properties<string>().AreUnicode(false)
            .HaveMaxLength(10);
    }
}
