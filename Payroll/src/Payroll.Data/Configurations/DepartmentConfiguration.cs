using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Payroll.Data.Configurations;

public class DepartmentConfiguration
    : IEntityTypeConfiguration<DepartmentEntity>
{
    public void Configure(EntityTypeBuilder<DepartmentEntity> builder)
    {
        builder.ToTable("Departments");
        builder.HasKey(d => d.DepartmentId);   // INT IDENTITY by convention
        builder.Property(d => d.Name).HasMaxLength(50).IsUnicode();
        builder.HasIndex(d => d.Name).IsUnique()
            .HasDatabaseName("UQ_Departments_Name");

        // Seed data: rows the migration inserts. HasData needs the keys.
        builder.HasData(
            new DepartmentEntity { DepartmentId = 1, Name = "Finance" },
            new DepartmentEntity { DepartmentId = 2, Name = "Operations" },
            new DepartmentEntity { DepartmentId = 3, Name = "Sales" },
            new DepartmentEntity { DepartmentId = 4, Name = "HR" },
            new DepartmentEntity { DepartmentId = 5, Name = "Warehouse" });
    }
}
