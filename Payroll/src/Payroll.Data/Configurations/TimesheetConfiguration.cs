using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Payroll.Data.Configurations;

public class TimesheetConfiguration : IEntityTypeConfiguration<TimesheetEntity>
{
    public void Configure(EntityTypeBuilder<TimesheetEntity> builder)
    {
        builder.ToTable("Timesheets", t =>
        {
            t.HasCheckConstraint("CK_Timesheets_Kind", "Kind = 'Daily'");
            t.HasCheckConstraint("CK_Timesheets_FirstOfMonth",
                "DAY(PeriodStart) = 1");
            t.HasCheckConstraint("CK_Timesheets_DaysInMonth",
                "DaysWorked <= DAY(EOMONTH(PeriodStart))");
        });
        builder.HasKey(t => new { t.StaffId, t.PeriodStart });
        builder.Property(t => t.Kind).HasDefaultValue("Daily");
        builder.HasOne(t => t.Employee)
            .WithMany(e => e.Timesheets)
            .HasForeignKey(t => new { t.StaffId, t.Kind })
            .HasPrincipalKey(e => new { e.StaffId, e.Kind })
            .HasConstraintName("FK_Timesheets_Employees")
            .OnDelete(DeleteBehavior.Restrict);
    }
}
