using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Payroll.Data.Configurations;

// The rates the stored procedure uses, in force from a date. Seeded here:
// fixed reference data that every copy of the database needs.
public class PayrollRulesConfiguration
    : IEntityTypeConfiguration<PayrollRulesEntity>
{
    public static readonly DateOnly From2026 = new(2026, 1, 1);

    public void Configure(EntityTypeBuilder<PayrollRulesEntity> builder)
    {
        builder.ToTable("PayrollRules");
        builder.HasKey(r => r.EffectiveFrom);
        builder.Property(r => r.PensionRate).HasPrecision(5, 4);
        builder.Property(r => r.EmployerPensionRate).HasPrecision(5, 4);
        builder.Property(r => r.NhfRate).HasPrecision(5, 4);
        builder.Property(r => r.RentReliefRate).HasPrecision(5, 4);
        builder.HasMany(r => r.TaxBands)
            .WithOne()
            .HasForeignKey(b => b.EffectiveFrom)
            .HasConstraintName("FK_TaxBands_PayrollRules")
            .OnDelete(DeleteBehavior.Restrict);

        // Nigeria Tax Act 2025 (from 1 January 2026); Pension Reform Act 2014
        builder.HasData(new PayrollRulesEntity
        {
            EffectiveFrom = From2026,
            PensionRate = 0.08m,
            EmployerPensionRate = 0.10m,
            NhfRate = 0.025m,
            RentReliefRate = 0.20m,
            RentReliefCap = 500_000m,
            MinimumWage = 70_000m,
        });
    }
}
