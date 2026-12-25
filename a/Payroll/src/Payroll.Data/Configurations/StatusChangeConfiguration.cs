using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Payroll.Data.Configurations;

public class StatusChangeConfiguration
    : IEntityTypeConfiguration<StatusChangeEntity>
{
    public void Configure(EntityTypeBuilder<StatusChangeEntity> builder)
    {
        builder.ToTable("StatusChanges", t => t.HasCheckConstraint(
            "CK_StatusChanges_Status",
            "Status IN ('Active', 'OnLeave', 'Suspended')"));
        builder.HasKey(s => new { s.StaffId, s.EffectiveFrom });
        builder.HasOne(s => s.Employee)
            .WithMany(e => e.StatusChanges)
            .HasForeignKey(s => s.StaffId)
            .HasConstraintName("FK_StatusChanges_Employees")
            .OnDelete(DeleteBehavior.Restrict);
    }
}
