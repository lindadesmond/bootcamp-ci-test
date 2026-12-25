using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Payroll.Data.Configurations;

public class EmployeeConfiguration : IEntityTypeConfiguration<EmployeeEntity>
{
    public void Configure(EntityTypeBuilder<EmployeeEntity> builder)
    {
        builder.ToTable("Employees", t =>
        {
            t.HasCheckConstraint("CK_Employees_StaffId",
                "StaffId LIKE '[A-Z][A-Z][0-9][0-9][0-9]'");
            t.HasCheckConstraint("CK_Employees_Kind",
                "Kind IN ('Salaried', 'Daily')");
            t.HasCheckConstraint("CK_Employees_AnnualRent", "AnnualRent >= 0");
            t.HasCheckConstraint("CK_Employees_ExitAfterHire",
                "ExitDate >= HireDate");
        });
        builder.HasKey(e => e.StaffId);
        // (StaffId, Kind) is unique too, so the pay tables can point at it
        builder.HasAlternateKey(e => new { e.StaffId, e.Kind })
            .HasName("UQ_Employees_StaffId_Kind");
        builder.Property(e => e.Name).HasMaxLength(100).IsUnicode();
        builder.Property(e => e.Email).HasMaxLength(100);

        builder.HasOne(e => e.Department)
            .WithMany(d => d.Employees)
            .HasForeignKey(e => e.DepartmentId)
            .HasConstraintName("FK_Employees_Departments")
            .OnDelete(DeleteBehavior.Restrict);
    }
}
