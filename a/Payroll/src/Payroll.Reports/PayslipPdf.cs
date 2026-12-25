using System.Globalization;
using Payroll.Domain;
using QuestPDF;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace Payroll.Reports;

// The adapter behind the IPayslipDocument port (Week 13): one A4 page, drawn
// with QuestPDF. A document is a tree of containers: a page has a header, a
// content and a footer; the content is a column of items; an item is a row,
// a table or a text. All the figures come ready from PayslipSheet.
public sealed class PayslipPdf : IPayslipDocument
{
    static PayslipPdf()
    {
        // You must say which licence you use. Community is free for people,
        // charities, teaching, and companies under 1 million US dollars a
        // year: check QuestPDF's own terms before using it at work.
        Settings.License = LicenseType.Community;
    }

    public byte[] Create(PayslipSheet sheet) => Document.Create(document =>
        document.Page(page =>
        {
            page.Size(PageSizes.A4);
            page.Margin(2, Unit.Centimetre);
            page.DefaultTextStyle(text => text.FontSize(11));
            page.Header().Element(header => Header(header, sheet));
            page.Content().PaddingVertical(20).Column(column =>
            {
                column.Spacing(18);
                column.Item().Element(item => Person(item, sheet));
                column.Item().Element(item => Pay(item, sheet));
                column.Item().Element(item => Net(item, sheet));
                column.Item().Element(item => YearToDate(item, sheet));
            });
            page.Footer().Element(Footer);
        }))
        .WithMetadata(new DocumentMetadata
        {
            Title = $"Payslip {sheet.StaffId} {sheet.Period.Key}",
            Author = sheet.Employer,
            Language = "en-NG",
        })
        .GeneratePdf();

    private static void Header(IContainer container, PayslipSheet sheet) =>
        container.BorderBottom(2).BorderColor(Colors.Green.Darken3)
            .PaddingBottom(8).Row(row =>
            {
                row.RelativeItem().Text(sheet.Employer).FontSize(18).Bold();
                row.AutoItem().AlignBottom()
                    .Text($"Payslip for {Month(sheet.Period)}").FontSize(13);
            });

    private static void Person(IContainer container, PayslipSheet sheet) =>
        container.Row(row =>
        {
            row.RelativeItem().Column(left =>
            {
                left.Item().Text(sheet.Name).FontSize(14).SemiBold();
                left.Item().Text($"Staff id {sheet.StaffId}");
            });
            row.RelativeItem().Column(right =>
            {
                right.Item().AlignRight().Text(sheet.Department);
                right.Item().AlignRight().Text($"Days paid: {sheet.Days}");
            });
        });

    private static void Pay(IContainer container, PayslipSheet sheet) =>
        container.Table(table =>
        {
            table.ColumnsDefinition(columns =>
            {
                columns.RelativeColumn(3);
                columns.RelativeColumn(2);
            });
            // A header is repeated if the table runs over to another page
            table.Header(header =>
            {
                header.Cell().Element(HeaderCell).Text("Pay and deductions");
                header.Cell().Element(HeaderCell).AlignRight().Text("Amount");
            });
            Line("Gross pay", sheet.Gross);
            foreach (PayslipAmount d in sheet.Deductions)
            {
                Line(d.Label, -d.Amount);
            }
            Line("Total deductions", -sheet.TotalDeductions, bold: true);

            void Line(string label, decimal amount, bool bold = false)
            {
                TextBlockDescriptor left = table.Cell().Element(BodyCell)
                    .Text(label);
                TextBlockDescriptor right = table.Cell().Element(BodyCell)
                    .AlignRight().Text(Naira(amount));
                if (bold)
                {
                    left.Bold();
                    right.Bold();
                }
            }
        });

    private static void Net(IContainer container, PayslipSheet sheet) =>
        container.Background(Colors.Green.Lighten5).Padding(12).Row(row =>
        {
            row.RelativeItem().Text("Net pay, to your bank").FontSize(14)
                .Bold();
            row.AutoItem().Text(Naira(sheet.Net)).FontSize(16).Bold();
        });

    private static void YearToDate(IContainer container, PayslipSheet sheet) =>
        container.Column(column =>
        {
            column.Spacing(6);
            column.Item().Text($"{sheet.Period.Start.Year} so far").Bold();
            column.Item().Row(row =>
            {
                foreach (PayslipAmount total in sheet.YearToDate)
                {
                    row.RelativeItem().Column(box =>
                    {
                        box.Item().Text(total.Label).FontSize(9)
                            .FontColor(Colors.Grey.Darken2);
                        box.Item().Text(Naira(total.Amount));
                    });
                }
            });
            column.Item().Text("Your employer also paid " +
                $"{Naira(sheet.EmployerPension)} into your pension this " +
                "month.").FontSize(9);
        });

    private static void Footer(IContainer container) =>
        container.AlignCenter().Text(text =>
        {
            text.DefaultTextStyle(style => style.FontSize(8)
                .FontColor(Colors.Grey.Darken1));
            text.Span("Training example: fictional people. Page ");
            text.CurrentPageNumber();
            text.Span(" of ");
            text.TotalPages();
        });

    private static IContainer HeaderCell(IContainer cell) =>
        cell.Background(Colors.Green.Darken3).Padding(6)
            .DefaultTextStyle(text => text.FontColor(Colors.White).Bold());

    private static IContainer BodyCell(IContainer cell) =>
        cell.BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten1).Padding(6);

    // The same whatever the server's language is
    private static string Month(PayPeriod period) =>
        period.Start.ToString("MMMM yyyy", CultureInfo.InvariantCulture);

    private static string Naira(decimal amount) =>
        (amount < 0 ? "-" : "") + "\u20A6" + Math.Abs(amount)
            .ToString("N2", CultureInfo.InvariantCulture);
}
