using ClosedXML.Excel;
using Payroll.Domain;

namespace Payroll.Reports;

// The adapter behind the IRunWorkbook port (Week 13): a pay run as an Excel
// file, made with ClosedXML. Numbers go in as NUMBERS and totals as
// FORMULAS, so the accountant can sort, filter and check them.
public sealed class RunWorkbook : IRunWorkbook
{
    private const string Money = "#,##0.00";

    private static readonly string[] Headings =
    [
        "Staff id", "Name", "Department", "Kind", "Days", "Gross", "Pension",
        "NHF", "PAYE", "Net", "Employer pension",
    ];

    public byte[] Create(string employer, RunSummary run)
    {
        using XLWorkbook book = new();
        book.Properties.Title = $"Pay run {run.Period.Key}";
        book.Properties.Author = employer;
        IXLWorksheet sheet = book.AddWorksheet($"Payslips {run.Period.Key}");
        Heading(sheet, Headings);

        int row = 1;                       // Excel counts from 1
        foreach (PayslipLine p in run.Payslips)
        {
            row++;
            // A text goes in as text, even one that starts with "="
            sheet.Cell(row, 1).Value = p.StaffId;
            sheet.Cell(row, 2).Value = p.Name;
            sheet.Cell(row, 3).Value = p.Department;
            sheet.Cell(row, 4).Value = p.Kind;
            sheet.Cell(row, 5).Value = p.Days;
            sheet.Cell(row, 6).Value = p.Gross;
            sheet.Cell(row, 7).Value = p.Pension;
            sheet.Cell(row, 8).Value = p.Nhf;
            sheet.Cell(row, 9).Value = p.Paye;
            sheet.Cell(row, 10).Value = p.Net;
            sheet.Cell(row, 11).Value = p.EmployerPension;
        }

        int last = row;
        int total = last + 1;
        sheet.Cell(total, 1).Value = "Total";
        for (int column = 6; column <= Headings.Length; column++)
        {
            string letter = sheet.Column(column).ColumnLetter();
            sheet.Cell(total, column).FormulaA1 =
                $"SUM({letter}2:{letter}{last})";
        }
        sheet.Row(total).Style.Font.Bold = true;
        sheet.Range(2, 6, total, Headings.Length)
            .Style.NumberFormat.Format = Money;

        sheet.SheetView.FreezeRows(1);     // the headings stay when you scroll
        sheet.Range(1, 1, last, Headings.Length).SetAutoFilter();
        sheet.Column(2).Width = 24;
        sheet.Columns(3, 5).Width = 13;
        sheet.Columns(6, Headings.Length).Width = 17;
        sheet.Range(1, 5, 1, Headings.Length).Style.Alignment.Horizontal =
            XLAlignmentHorizontalValues.Right;
        // On paper: sideways, all the columns on one page
        sheet.PageSetup.PageOrientation = XLPageOrientation.Landscape;
        sheet.PageSetup.FitToPages(1, 0);

        Departments(book, run);
        return Bytes(book);
    }

    private static void Departments(XLWorkbook book, RunSummary run)
    {
        IXLWorksheet sheet = book.AddWorksheet("By department");
        Heading(sheet, ["Department", "People", "Gross", "Employer cost"]);
        int row = 1;
        foreach (DepartmentCost d in PayrollAnalytics.CostByDepartment(run))
        {
            row++;
            sheet.Cell(row, 1).Value = d.Department;
            sheet.Cell(row, 2).Value = d.People;
            sheet.Cell(row, 3).Value = d.Gross;
            sheet.Cell(row, 4).Value = d.EmployerCost;
        }
        sheet.Range(2, 3, row, 4).Style.NumberFormat.Format = Money;
        sheet.Range(1, 2, 1, 4).Style.Alignment.Horizontal =
            XLAlignmentHorizontalValues.Right;
        sheet.Column(1).Width = 16;
        sheet.Columns(3, 4).Width = 17;
    }

    private static void Heading(IXLWorksheet sheet, string[] headings)
    {
        for (int i = 0; i < headings.Length; i++)
        {
            sheet.Cell(1, i + 1).Value = headings[i];
        }
        IXLStyle style = sheet.Range(1, 1, 1, headings.Length).Style;
        style.Font.Bold = true;
        style.Font.FontColor = XLColor.White;
        style.Fill.BackgroundColor = XLColor.FromHtml("#1B5E20");
    }

    private static byte[] Bytes(XLWorkbook book)
    {
        using MemoryStream stream = new();
        // Work the formulas out now: a phone's viewer shows the saved answer
        // and does not calculate
        book.SaveAs(stream, new SaveOptions
        {
            EvaluateFormulasBeforeSaving = true,
        });
        return stream.ToArray();
    }
}
