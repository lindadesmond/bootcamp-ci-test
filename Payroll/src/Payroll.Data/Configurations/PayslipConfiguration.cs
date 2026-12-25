using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Payroll.Data.Configurations;

public class PayslipConfiguration : IEntityTypeConfiguration<PayslipEntity>
{
    public void Configure(EntityTypeBuilder<PayslipEntity> builder)
    {
        builder.ToTable("Payslips", t => t.HasCheckConstraint(
            "CK_Payslips_NotNegative",
            "Gross >= 0 AND Pension >= 0 AND Nhf >= 0 AND Paye >= 0 " +
            "AND EmployerPension >= 0"));
        // One payslip per person per run
        builder.HasKey(p => new { p.PayRunId, p.StaffId });

        // Worked out by SQL Server and stored, so it can never disagree
        builder.Property(p => p.Net)
            .HasComputedColumnSql("[Gross] - [Pension] - [Nhf] - [Paye]",
                stored: true);

        builder.HasOne(p => p.PayRun)
            .WithMany(r => r.Payslips)
            .HasForeignKey(p => p.PayRunId)
            .HasConstraintName("FK_Payslips_PayRuns")
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(p => p.Employee)
            .WithMany()
            .HasForeignKey(p => p.StaffId)
            .HasConstraintName("FK_Payslips_Employees")
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(p => p.Department)
            .WithMany()
            .HasForeignKey(p => p.DepartmentId)
            .HasConstraintName("FK_Payslips_Departments")
            .OnDelete(DeleteBehavior.Restrict);

        // "One person's payslips across months": find them by StaffId, and
        // read Gross and Net from the index itself (Week 5, TODO 10)
        builder.HasIndex(p => p.StaffId)
            .HasDatabaseName("IX_Payslips_StaffId")
            .IncludeProperties(p => new { p.Gross, p.Net });
    }
}
