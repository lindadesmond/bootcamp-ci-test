using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Payroll.Data.Configurations;

public class SalaryConfiguration : IEntityTypeConfiguration<SalaryEntity>
{
    public void Configure(EntityTypeBuilder<SalaryEntity> builder)
    {
        builder.ToTable("SalaryHistory", t =>
        {
            t.HasCheckConstraint("CK_SalaryHistory_Kind", "Kind = 'Salaried'");
            t.HasCheckConstraint("CK_SalaryHistory_Pay",
                "Basic >= 0 AND Housing >= 0 AND Transport >= 0 "
                + "AND Other >= 0");
        });
        builder.HasKey(s => new { s.StaffId, s.EffectiveFrom });
        builder.Property(s => s.Kind).HasDefaultValue("Salaried");

        // Two columns point at Employees (StaffId, Kind): only a Salaried
        // employee can have a salary.
        builder.HasOne(s => s.Employee)
            .WithMany(e => e.Salaries)
            .HasForeignKey(s => new { s.StaffId, s.Kind })
            .HasPrincipalKey(e => new { e.StaffId, e.Kind })
            .HasConstraintName("FK_SalaryHistory_Employees")
            .OnDelete(DeleteBehavior.Restrict);
    }
}
