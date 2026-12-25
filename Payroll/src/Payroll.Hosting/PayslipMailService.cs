using System.Globalization;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Payroll.Domain;

namespace Payroll.Hosting;

// What happened to one month's payslips. Staff ids, never names.
public record MailSummary(int Sent, List<string> NoAddress,
    List<string> Failed);

// E-mails a month's payslips, each with its PDF (Week 13)
public sealed class PayslipMailService
{
    private readonly IPayRunStore _runs;
    private readonly IPayslipMailLog _log;
    private readonly ReportService _reports;
    private readonly IMailSender _sender;
    private readonly TimeProvider _clock;
    private readonly PayrollOptions _options;
    private readonly ILogger<PayslipMailService> _logger;

    public PayslipMailService(IPayRunStore runs, IPayslipMailLog log,
        ReportService reports, IMailSender sender, TimeProvider clock,
        IOptions<PayrollOptions> options, ILogger<PayslipMailService> logger)
    {
        _runs = runs;
        _log = log;
        _reports = reports;
        _sender = sender;
        _clock = clock;
        _options = options.Value;
        _logger = logger;
    }

    // How many of the month's payslips are still to be sent
    public async Task<int> WaitingAsync(PayPeriod period) =>
        (await _log.NotYetSentAsync(period)).Count;

    // Safe to press twice: a payslip that was sent is not sent again, and
    // one that failed is tried again
    public async Task<Result<MailSummary>> SendMonthAsync(PayPeriod period)
    {
        if (!await _runs.IsPaidAsync(period))
        {
            return Result<MailSummary>.Failure("run.missing",
                $"{period} has not been paid");
        }
        int sent = 0;
        List<string> noAddress = [];
        List<string> failed = [];
        foreach (PayslipRecipient person in
            await _log.NotYetSentAsync(period))
        {
            if (person.Email is null)
            {
                noAddress.Add(person.StaffId);
                continue;
            }
            ReportFile pdf = (await _reports.PayslipPdfAsync(person.StaffId,
                period)).Value;
            try
            {
                await _sender.SendAsync(Message(person, person.Email, period,
                    pdf));
            }
            catch (MailNotSentException ex)
            {
                // One bad address must not stop the others
                Log.PayslipNotSent(_logger, person.StaffId, period.Key,
                    ex.Message);
                failed.Add(person.StaffId);
                continue;
            }
            // Straight after EACH message: if the program stops now, only
            // this person could get it twice - and nobody never
            await _log.RecordSentAsync(period, person.StaffId,
                _clock.GetUtcNow().UtcDateTime);
            sent++;
        }
        Log.PayslipsSent(_logger, period.Key, sent, noAddress.Count,
            failed.Count);
        return Result<MailSummary>.Success(new MailSummary(sent, noAddress,
            failed));
    }

    // No amounts here: the text of a message is shown on locked phones and
    // is easy to forward. The figures are only in the PDF.
    private OutgoingMail Message(PayslipRecipient person, string address,
        PayPeriod period, ReportFile pdf)
    {
        string month = period.Start.ToString("MMMM yyyy",
            CultureInfo.InvariantCulture);
        return new OutgoingMail(address, $"Your payslip for {month}",
            $"""
            Dear {person.Name},

            Your payslip for {month} is attached.
            If something in it looks wrong, please tell the payroll office.

            This message is not for you? Then please delete it, and tell us.

            {_options.Employer}, payroll office
            """,
            new MailFile(pdf.FileName, pdf.ContentType, pdf.Content));
    }
}
