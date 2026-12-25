using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Payroll.Data.Configurations;

// A keyless type mapped to Week 5's view: EF Core reads it, never writes it,
// and migrations do not create it (the AddPayrollProcedure migration does).
public class PayRunTotalsConfiguration
    : IEntityTypeConfiguration<PayRunTotalsView>
{
    public void Configure(EntityTypeBuilder<PayRunTotalsView> builder)
    {
        builder.HasNoKey().ToView("vw_PayRunTotals");
        builder.Property(v => v.Gross).HasPrecision(38, 2);
        builder.Property(v => v.Paye).HasPrecision(38, 2);
        builder.Property(v => v.Pension).HasPrecision(38, 2);
        builder.Property(v => v.Nhf).HasPrecision(38, 2);
        builder.Property(v => v.Net).HasPrecision(38, 2);
        builder.Property(v => v.EmployerCost).HasPrecision(38, 2);
    }
}
