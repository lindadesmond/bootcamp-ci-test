using Microsoft.Extensions.Options;
using Payroll.Domain;

namespace Payroll.Hosting;

// A finished file, ready to download or to attach (Week 13)
public record ReportFile(string FileName, string ContentType, byte[] Content);

// Collects the figures and has them drawn. It knows no PDF and no Excel
// library: only the two ports.
public sealed class ReportService
{
    public const string PdfType = "application/pdf";
    public const string ExcelType =
        "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";

    private readonly EmployeeService _employees;
    private readonly IPayRunStore _runs;
    private readonly IPayslipDocument _payslips;
    private readonly IRunWorkbook _workbooks;
    private readonly IAnnualTax _annualTax;
    private readonly PayrollOptions _options;

    public ReportService(EmployeeService employees, IPayRunStore runs,
        IPayslipDocument payslips, IRunWorkbook workbooks, IAnnualTax annualTax,
        IOptions<PayrollOptions> options)
    {
        _employees = employees;
        _runs = runs;
        _payslips = payslips;
        _workbooks = workbooks;
        _annualTax = annualTax;
        _options = options.Value;
    }

    // One person's payslip as a PDF. WHO may ask is the caller's question.
    public async Task<Result<ReportFile>> PayslipPdfAsync(string staffId,
        PayPeriod period)
    {
        Result<EmployeeProfile> person = await _employees.FindAsync(staffId);
        if (!person.IsSuccess)
        {
            return Result<ReportFile>.Failure(person.Error!);
        }
        List<PayslipHistoryLine> history =
            (await _employees.PayslipsAsync(staffId)).Value;
        PayslipSheet? sheet = PayslipSheet.From(_options.Employer,
            person.Value, history, period);
        return sheet is null
            ? Result<ReportFile>.Failure(EmployeeService.PayslipMissingCode,
                $"{staffId} has no payslip for {period.Key}")
            : Result<ReportFile>.Success(new ReportFile(sheet.FileName,
                PdfType, _payslips.Create(sheet)));
    }

    // Each person's year, for the annual PAYE return (Week 14). Personal, so
    // never kept in memory.
    public Task<List<AnnualTaxLine>> AnnualTaxAsync(int year,
        CancellationToken cancellationToken = default) =>
        _annualTax.ForYearAsync(year, cancellationToken);

    // A whole month as an Excel file
    public async Task<Result<ReportFile>> RunWorkbookAsync(PayPeriod period)
    {
        RunSummary? run = await _runs.LoadAsync(period);
        return run is null
            ? Result<ReportFile>.Failure("run.missing",
                $"{period} has not been paid")
            : Result<ReportFile>.Success(new ReportFile(
                $"payroll-{period.Key}.xlsx", ExcelType,
                _workbooks.Create(_options.Employer, run)));
    }
}
