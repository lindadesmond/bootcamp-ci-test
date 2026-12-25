using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Payroll.Domain;

namespace Payroll.Data.Configurations;

public class EmployeeDocumentConfiguration
    : IEntityTypeConfiguration<EmployeeDocumentEntity>
{
    public void Configure(EntityTypeBuilder<EmployeeDocumentEntity> builder)
    {
        builder.ToTable("EmployeeDocuments");
        builder.HasKey(d => d.DocumentId);
        // "Contract" in the table, not 0: readable, and safe to reorder
        builder.Property(d => d.Kind).HasConversion<string>()
            .IsUnicode(false).HasMaxLength(20);
        // People name files in every language
        builder.Property(d => d.FileName).IsUnicode()
            .HasMaxLength(DocumentRules.MaxNameLength);
        builder.Property(d => d.StoredName).HasMaxLength(40);
        builder.Property(d => d.ContentType).HasMaxLength(50);
        builder.Property(d => d.UploadedAt).HasColumnType("datetime2(0)");
        builder.Property(d => d.UploadedBy).IsUnicode().HasMaxLength(256);
        builder.HasIndex(d => d.StoredName).IsUnique()
            .HasDatabaseName("UQ_EmployeeDocuments_StoredName");
        builder.HasOne(d => d.Employee)
            .WithMany()
            .HasForeignKey(d => d.StaffId)
            .HasConstraintName("FK_EmployeeDocuments_Employees")
            .OnDelete(DeleteBehavior.Restrict);
    }
}
