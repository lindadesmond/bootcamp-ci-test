using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Payroll.Data.Configurations;

public class TaxBandConfiguration : IEntityTypeConfiguration<TaxBandEntity>
{
    public void Configure(EntityTypeBuilder<TaxBandEntity> builder)
    {
        builder.ToTable("TaxBands", t =>
        {
            t.HasCheckConstraint("CK_TaxBands_Rate", "Rate BETWEEN 0 AND 1");
            t.HasCheckConstraint("CK_TaxBands_Range", "ToAmount > FromAmount");
        });
        builder.HasKey(b => new { b.EffectiveFrom, b.BandNo });
        builder.Property(b => b.FromAmount).HasPrecision(14, 2);
        builder.Property(b => b.ToAmount).HasPrecision(14, 2);
        builder.Property(b => b.Rate).HasPrecision(5, 4);

        DateOnly from = PayrollRulesConfiguration.From2026;
        builder.HasData(
            Band(from, 1, 0m, 800_000m, 0.00m),
            Band(from, 2, 800_000m, 3_000_000m, 0.15m),
            Band(from, 3, 3_000_000m, 12_000_000m, 0.18m),
            Band(from, 4, 12_000_000m, 25_000_000m, 0.21m),
            Band(from, 5, 25_000_000m, 50_000_000m, 0.23m),
            Band(from, 6, 50_000_000m, null, 0.25m));
    }

    private static TaxBandEntity Band(DateOnly from, byte no, decimal low,
        decimal? high, decimal rate) => new()
    {
        EffectiveFrom = from,
        BandNo = no,
        FromAmount = low,
        ToAmount = high,
        Rate = rate,
    };
}
