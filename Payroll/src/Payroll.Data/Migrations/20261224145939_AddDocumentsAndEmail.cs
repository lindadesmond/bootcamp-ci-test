using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Payroll.Data.Migrations;

/// <inheritdoc />
public partial class _20261224145939_AddDocumentsAndEmail : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "Email",
            table: "Employees",
            type: "varchar(100)",
            unicode: false,
            maxLength: 100,
            nullable: true);

        migrationBuilder.CreateTable(
            name: "EmployeeDocuments",
            columns: table => new
            {
                DocumentId = table.Column<int>(type: "int", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                StaffId = table.Column<string>(type: "varchar(10)", unicode: false, maxLength: 10, nullable: false),
                Kind = table.Column<string>(type: "varchar(20)", unicode: false, maxLength: 20, nullable: false),
                FileName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                StoredName = table.Column<string>(type: "varchar(40)", unicode: false, maxLength: 40, nullable: false),
                ContentType = table.Column<string>(type: "varchar(50)", unicode: false, maxLength: 50, nullable: false),
                Length = table.Column<long>(type: "bigint", nullable: false),
                UploadedAt = table.Column<DateTime>(type: "datetime2(0)", nullable: false),
                UploadedBy = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_EmployeeDocuments", x => x.DocumentId);
                table.ForeignKey(
                    name: "FK_EmployeeDocuments_Employees",
                    column: x => x.StaffId,
                    principalTable: "Employees",
                    principalColumn: "StaffId",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "PayslipEmails",
            columns: table => new
            {
                PayRunId = table.Column<int>(type: "int", nullable: false),
                StaffId = table.Column<string>(type: "varchar(10)", unicode: false, maxLength: 10, nullable: false),
                SentAt = table.Column<DateTime>(type: "datetime2(0)", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PayslipEmails", x => new { x.PayRunId, x.StaffId });
                table.ForeignKey(
                    name: "FK_PayslipEmails_Payslips",
                    columns: x => new { x.PayRunId, x.StaffId },
                    principalTable: "Payslips",
                    principalColumns: new[] { "PayRunId", "StaffId" },
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "IX_EmployeeDocuments_StaffId",
            table: "EmployeeDocuments",
            column: "StaffId");

        migrationBuilder.CreateIndex(
            name: "UQ_EmployeeDocuments_StoredName",
            table: "EmployeeDocuments",
            column: "StoredName",
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "EmployeeDocuments");

        migrationBuilder.DropTable(
            name: "PayslipEmails");

        migrationBuilder.DropColumn(
            name: "Email",
            table: "Employees");
    }
}
