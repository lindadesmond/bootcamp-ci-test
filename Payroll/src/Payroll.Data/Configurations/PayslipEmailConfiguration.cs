using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Payroll.Data.Configurations;

public class PayslipEmailConfiguration
    : IEntityTypeConfiguration<PayslipEmailEntity>
{
    public void Configure(EntityTypeBuilder<PayslipEmailEntity> builder)
    {
        builder.ToTable("PayslipEmails");
        builder.HasKey(e => new { e.PayRunId, e.StaffId });
        builder.Property(e => e.SentAt).HasColumnType("datetime2(0)");
        builder.HasOne(e => e.Payslip)
            .WithOne()
            .HasForeignKey<PayslipEmailEntity>(
                e => new { e.PayRunId, e.StaffId })
            .HasConstraintName("FK_PayslipEmails_Payslips")
            .OnDelete(DeleteBehavior.Restrict);
    }
}
