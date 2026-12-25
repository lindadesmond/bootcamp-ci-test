using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace Payroll.Data.Migrations;

/// <inheritdoc />
public partial class _20261218224122_InitialCreate : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "Departments",
            columns: table => new
            {
                DepartmentId = table.Column<int>(type: "int", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                Name = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Departments", x => x.DepartmentId);
            });

        migrationBuilder.CreateTable(
            name: "PayrollRules",
            columns: table => new
            {
                EffectiveFrom = table.Column<DateOnly>(type: "date", nullable: false),
                PensionRate = table.Column<decimal>(type: "decimal(5,4)", precision: 5, scale: 4, nullable: false),
                EmployerPensionRate = table.Column<decimal>(type: "decimal(5,4)", precision: 5, scale: 4, nullable: false),
                NhfRate = table.Column<decimal>(type: "decimal(5,4)", precision: 5, scale: 4, nullable: false),
                RentReliefRate = table.Column<decimal>(type: "decimal(5,4)", precision: 5, scale: 4, nullable: false),
                RentReliefCap = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: false),
                MinimumWage = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PayrollRules", x => x.EffectiveFrom);
            });

        migrationBuilder.CreateTable(
            name: "PayRuns",
            columns: table => new
            {
                PayRunId = table.Column<int>(type: "int", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                PeriodStart = table.Column<DateOnly>(type: "date", nullable: false),
                RunAt = table.Column<DateTime>(type: "datetime2(0)", nullable: false, defaultValueSql: "SYSDATETIME()"),
                RunBy = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false, defaultValueSql: "SUSER_SNAME()")
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PayRuns", x => x.PayRunId);
                table.CheckConstraint("CK_PayRuns_FirstOfMonth", "DAY(PeriodStart) = 1");
            });

        migrationBuilder.CreateTable(
            name: "Employees",
            columns: table => new
            {
                StaffId = table.Column<string>(type: "varchar(10)", unicode: false, maxLength: 10, nullable: false),
                Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                DepartmentId = table.Column<int>(type: "int", nullable: false),
                Kind = table.Column<string>(type: "varchar(10)", unicode: false, maxLength: 10, nullable: false),
                HireDate = table.Column<DateOnly>(type: "date", nullable: false),
                ExitDate = table.Column<DateOnly>(type: "date", nullable: true),
                AnnualRent = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Employees", x => x.StaffId);
                table.UniqueConstraint("UQ_Employees_StaffId_Kind", x => new { x.StaffId, x.Kind });
                table.CheckConstraint("CK_Employees_AnnualRent", "AnnualRent >= 0");
                table.CheckConstraint("CK_Employees_ExitAfterHire", "ExitDate >= HireDate");
                table.CheckConstraint("CK_Employees_Kind", "Kind IN ('Salaried', 'Daily')");
                table.CheckConstraint("CK_Employees_StaffId", "StaffId LIKE '[A-Z][A-Z][0-9][0-9][0-9]'");
                table.ForeignKey(
                    name: "FK_Employees_Departments",
                    column: x => x.DepartmentId,
                    principalTable: "Departments",
                    principalColumn: "DepartmentId",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "TaxBands",
            columns: table => new
            {
                EffectiveFrom = table.Column<DateOnly>(type: "date", nullable: false),
                BandNo = table.Column<byte>(type: "tinyint", nullable: false),
                FromAmount = table.Column<decimal>(type: "decimal(14,2)", precision: 14, scale: 2, nullable: false),
                ToAmount = table.Column<decimal>(type: "decimal(14,2)", precision: 14, scale: 2, nullable: true),
                Rate = table.Column<decimal>(type: "decimal(5,4)", precision: 5, scale: 4, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_TaxBands", x => new { x.EffectiveFrom, x.BandNo });
                table.CheckConstraint("CK_TaxBands_Range", "ToAmount > FromAmount");
                table.CheckConstraint("CK_TaxBands_Rate", "Rate BETWEEN 0 AND 1");
                table.ForeignKey(
                    name: "FK_TaxBands_PayrollRules",
                    column: x => x.EffectiveFrom,
                    principalTable: "PayrollRules",
                    principalColumn: "EffectiveFrom",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "DailyRateHistory",
            columns: table => new
            {
                StaffId = table.Column<string>(type: "varchar(10)", unicode: false, maxLength: 10, nullable: false),
                EffectiveFrom = table.Column<DateOnly>(type: "date", nullable: false),
                Kind = table.Column<string>(type: "varchar(10)", unicode: false, maxLength: 10, nullable: false, defaultValue: "Daily"),
                DailyRate = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_DailyRateHistory", x => new { x.StaffId, x.EffectiveFrom });
                table.CheckConstraint("CK_DailyRateHistory_DailyRate", "DailyRate >= 0");
                table.CheckConstraint("CK_DailyRateHistory_Kind", "Kind = 'Daily'");
                table.ForeignKey(
                    name: "FK_DailyRateHistory_Employees",
                    columns: x => new { x.StaffId, x.Kind },
                    principalTable: "Employees",
                    principalColumns: new[] { "StaffId", "Kind" },
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "Payslips",
            columns: table => new
            {
                PayRunId = table.Column<int>(type: "int", nullable: false),
                StaffId = table.Column<string>(type: "varchar(10)", unicode: false, maxLength: 10, nullable: false),
                DepartmentId = table.Column<int>(type: "int", nullable: false),
                Days = table.Column<byte>(type: "tinyint", nullable: false),
                Gross = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: false),
                Pension = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: false),
                Nhf = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: false),
                Paye = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: false),
                Net = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: false, computedColumnSql: "[Gross] - [Pension] - [Nhf] - [Paye]", stored: true),
                EmployerPension = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Payslips", x => new { x.PayRunId, x.StaffId });
                table.CheckConstraint("CK_Payslips_NotNegative", "Gross >= 0 AND Pension >= 0 AND Nhf >= 0 AND Paye >= 0 AND EmployerPension >= 0");
                table.ForeignKey(
                    name: "FK_Payslips_Departments",
                    column: x => x.DepartmentId,
                    principalTable: "Departments",
                    principalColumn: "DepartmentId",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_Payslips_Employees",
                    column: x => x.StaffId,
                    principalTable: "Employees",
                    principalColumn: "StaffId",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_Payslips_PayRuns",
                    column: x => x.PayRunId,
                    principalTable: "PayRuns",
                    principalColumn: "PayRunId",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "SalaryHistory",
            columns: table => new
            {
                StaffId = table.Column<string>(type: "varchar(10)", unicode: false, maxLength: 10, nullable: false),
                EffectiveFrom = table.Column<DateOnly>(type: "date", nullable: false),
                Kind = table.Column<string>(type: "varchar(10)", unicode: false, maxLength: 10, nullable: false, defaultValue: "Salaried"),
                Basic = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: false),
                Housing = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: false),
                Transport = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: false),
                Other = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: false),
                JoinsNhf = table.Column<bool>(type: "bit", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_SalaryHistory", x => new { x.StaffId, x.EffectiveFrom });
                table.CheckConstraint("CK_SalaryHistory_Kind", "Kind = 'Salaried'");
                table.CheckConstraint("CK_SalaryHistory_Pay", "Basic >= 0 AND Housing >= 0 AND Transport >= 0 AND Other >= 0");
                table.ForeignKey(
                    name: "FK_SalaryHistory_Employees",
                    columns: x => new { x.StaffId, x.Kind },
                    principalTable: "Employees",
                    principalColumns: new[] { "StaffId", "Kind" },
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "StatusChanges",
            columns: table => new
            {
                StaffId = table.Column<string>(type: "varchar(10)", unicode: false, maxLength: 10, nullable: false),
                EffectiveFrom = table.Column<DateOnly>(type: "date", nullable: false),
                Status = table.Column<string>(type: "varchar(10)", unicode: false, maxLength: 10, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_StatusChanges", x => new { x.StaffId, x.EffectiveFrom });
                table.CheckConstraint("CK_StatusChanges_Status", "Status IN ('Active', 'OnLeave', 'Suspended')");
                table.ForeignKey(
                    name: "FK_StatusChanges_Employees",
                    column: x => x.StaffId,
                    principalTable: "Employees",
                    principalColumn: "StaffId",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "Timesheets",
            columns: table => new
            {
                StaffId = table.Column<string>(type: "varchar(10)", unicode: false, maxLength: 10, nullable: false),
                PeriodStart = table.Column<DateOnly>(type: "date", nullable: false),
                Kind = table.Column<string>(type: "varchar(10)", unicode: false, maxLength: 10, nullable: false, defaultValue: "Daily"),
                DaysWorked = table.Column<byte>(type: "tinyint", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Timesheets", x => new { x.StaffId, x.PeriodStart });
                table.CheckConstraint("CK_Timesheets_DaysInMonth", "DaysWorked <= DAY(EOMONTH(PeriodStart))");
                table.CheckConstraint("CK_Timesheets_FirstOfMonth", "DAY(PeriodStart) = 1");
                table.CheckConstraint("CK_Timesheets_Kind", "Kind = 'Daily'");
                table.ForeignKey(
                    name: "FK_Timesheets_Employees",
                    columns: x => new { x.StaffId, x.Kind },
                    principalTable: "Employees",
                    principalColumns: new[] { "StaffId", "Kind" },
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.InsertData(
            table: "Departments",
            columns: new[] { "DepartmentId", "Name" },
            values: new object[,]
            {
                { 1, "Finance" },
                { 2, "Operations" },
                { 3, "Sales" },
                { 4, "HR" },
                { 5, "Warehouse" }
            });

        migrationBuilder.InsertData(
            table: "PayrollRules",
            columns: new[] { "EffectiveFrom", "EmployerPensionRate", "MinimumWage", "NhfRate", "PensionRate", "RentReliefCap", "RentReliefRate" },
            values: new object[] { new DateOnly(2026, 1, 1), 0.10m, 70000m, 0.025m, 0.08m, 500000m, 0.20m });

        migrationBuilder.InsertData(
            table: "TaxBands",
            columns: new[] { "BandNo", "EffectiveFrom", "FromAmount", "Rate", "ToAmount" },
            values: new object[,]
            {
                { (byte)1, new DateOnly(2026, 1, 1), 0m, 0.00m, 800000m },
                { (byte)2, new DateOnly(2026, 1, 1), 800000m, 0.15m, 3000000m },
                { (byte)3, new DateOnly(2026, 1, 1), 3000000m, 0.18m, 12000000m },
                { (byte)4, new DateOnly(2026, 1, 1), 12000000m, 0.21m, 25000000m },
                { (byte)5, new DateOnly(2026, 1, 1), 25000000m, 0.23m, 50000000m },
                { (byte)6, new DateOnly(2026, 1, 1), 50000000m, 0.25m, null }
            });

        migrationBuilder.CreateIndex(
            name: "IX_DailyRateHistory_StaffId_Kind",
            table: "DailyRateHistory",
            columns: new[] { "StaffId", "Kind" });

        migrationBuilder.CreateIndex(
            name: "UQ_Departments_Name",
            table: "Departments",
            column: "Name",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Employees_DepartmentId",
            table: "Employees",
            column: "DepartmentId");

        migrationBuilder.CreateIndex(
            name: "UQ_PayRuns_PeriodStart",
            table: "PayRuns",
            column: "PeriodStart",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Payslips_DepartmentId",
            table: "Payslips",
            column: "DepartmentId");

        migrationBuilder.CreateIndex(
            name: "IX_Payslips_StaffId",
            table: "Payslips",
            column: "StaffId")
            .Annotation("SqlServer:Include", new[] { "Gross", "Net" });

        migrationBuilder.CreateIndex(
            name: "IX_SalaryHistory_StaffId_Kind",
            table: "SalaryHistory",
            columns: new[] { "StaffId", "Kind" });

        migrationBuilder.CreateIndex(
            name: "IX_Timesheets_StaffId_Kind",
            table: "Timesheets",
            columns: new[] { "StaffId", "Kind" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "DailyRateHistory");

        migrationBuilder.DropTable(
            name: "Payslips");

        migrationBuilder.DropTable(
            name: "SalaryHistory");

        migrationBuilder.DropTable(
            name: "StatusChanges");

        migrationBuilder.DropTable(
            name: "TaxBands");

        migrationBuilder.DropTable(
            name: "Timesheets");

        migrationBuilder.DropTable(
            name: "PayRuns");

        migrationBuilder.DropTable(
            name: "PayrollRules");

        migrationBuilder.DropTable(
            name: "Employees");

        migrationBuilder.DropTable(
            name: "Departments");
    }
}
