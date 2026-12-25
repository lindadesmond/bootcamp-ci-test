using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Payroll.Data.Configurations;

public class DailyRateConfiguration : IEntityTypeConfiguration<DailyRateEntity>
{
    public void Configure(EntityTypeBuilder<DailyRateEntity> builder)
    {
        builder.ToTable("DailyRateHistory", t =>
        {
            t.HasCheckConstraint("CK_DailyRateHistory_Kind", "Kind = 'Daily'");
            t.HasCheckConstraint("CK_DailyRateHistory_DailyRate",
                "DailyRate >= 0");
        });
        builder.HasKey(r => new { r.StaffId, r.EffectiveFrom });
        builder.Property(r => r.Kind).HasDefaultValue("Daily");
        builder.HasOne(r => r.Employee)
            .WithMany(e => e.DailyRates)
            .HasForeignKey(r => new { r.StaffId, r.Kind })
            .HasPrincipalKey(e => new { e.StaffId, e.Kind })
            .HasConstraintName("FK_DailyRateHistory_Employees")
            .OnDelete(DeleteBehavior.Restrict);
    }
}
