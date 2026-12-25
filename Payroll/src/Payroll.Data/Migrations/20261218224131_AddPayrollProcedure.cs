using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Payroll.Data.Migrations;

/// <inheritdoc />
public partial class _20261218224131_AddPayrollProcedure : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // Week 5's views and stored procedure, from Payroll.Data/Sql. EF Core
        // cannot describe these in the model, so this migration runs the SQL
        // itself - one batch at a time.
        foreach (string batch in SqlScript.Batches("payroll-views.sql"))
        {
            migrationBuilder.Sql(batch);
        }
        foreach (string batch in SqlScript.Batches("payroll-procedure.sql"))
        {
            migrationBuilder.Sql(batch);
        }
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        // Undo Up, newest first: dotnet ef database update InitialCreate
        migrationBuilder.Sql("DROP PROCEDURE IF EXISTS dbo.usp_RunMonthlyPayroll;");
        migrationBuilder.Sql("DROP VIEW IF EXISTS dbo.vw_PayChanges;");
        migrationBuilder.Sql("DROP VIEW IF EXISTS dbo.vw_MonthlyCost;");
        migrationBuilder.Sql("DROP VIEW IF EXISTS dbo.vw_DepartmentCost;");
        migrationBuilder.Sql("DROP VIEW IF EXISTS dbo.vw_PayRunTotals;");
        migrationBuilder.Sql("DROP VIEW IF EXISTS dbo.vw_PayslipDetails;");
    }
}
