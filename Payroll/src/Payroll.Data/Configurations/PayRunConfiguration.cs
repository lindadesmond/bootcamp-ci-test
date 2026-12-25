using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Payroll.Data.Configurations;

public class PayRunConfiguration : IEntityTypeConfiguration<PayRunEntity>
{
    public void Configure(EntityTypeBuilder<PayRunEntity> builder)
    {
        builder.ToTable("PayRuns", t => t.HasCheckConstraint(
            "CK_PayRuns_FirstOfMonth", "DAY(PeriodStart) = 1"));
        builder.HasKey(r => r.PayRunId);
        // One run per month: a second run for the same month is refused
        builder.HasIndex(r => r.PeriodStart).IsUnique()
            .HasDatabaseName("UQ_PayRuns_PeriodStart");
        // SQL Server fills these in when EF Core leaves them out
        builder.Property(r => r.RunAt).HasColumnType("datetime2(0)")
            .HasDefaultValueSql("SYSDATETIME()");
        builder.Property(r => r.RunBy).HasMaxLength(128).IsUnicode()
            .HasDefaultValueSql("SUSER_SNAME()");
    }
}
