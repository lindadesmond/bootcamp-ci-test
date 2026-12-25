using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Payroll.Domain;
using Payroll.Hosting;
using Payroll.Mvc.Auth;
using Payroll.Mvc.Models;

namespace Payroll.Mvc.Controllers;

//   /runs                 -> Index: the paid months (Week 8's taster page)
//   /runs/2027-03         -> Details: one month by department
//   /runs/2027-03/excel   -> Excel: the month as a file (Week 13)
//   /runs/2027-03/email   -> POST Email: send the payslips (Week 13)
// Week 11: for the Payroll role only
[Authorize(Policy = Policies.ReadPay)]
[Route("runs")]
public class RunsController : Controller
{
    private readonly PayrollService _payroll;
    private readonly ReportService _reports;
    private readonly PayslipMailService _mail;

    public RunsController(PayrollService payroll, ReportService reports,
        PayslipMailService mail)
    {
        _payroll = payroll;
        _reports = reports;
        _mail = mail;
    }

    [HttpGet("")]
    public async Task<IActionResult> Index()
    {
        List<MonthTotals> months = await _payroll.RecentRunsAsync();
        return View(months);
    }

    [HttpGet("{month:length(7)}")]
    public async Task<IActionResult> Details(string month)
    {
        Result<PayPeriod> period = PayPeriod.Parse(month);
        if (!period.IsSuccess)
        {
            return NotFound();
        }
        Result<RunDetails> run = await _payroll.FindRunAsync(period.Value);
        return run.IsSuccess
            ? View(new RunPageViewModel(run.Value,
                await _mail.WaitingAsync(period.Value)))
            : NotFound();
    }

    [HttpGet("{month:length(7)}/excel")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> Excel(string month)
    {
        Result<PayPeriod> period = PayPeriod.Parse(month);
        if (!period.IsSuccess)
        {
            return NotFound();
        }
        Result<ReportFile> book =
            await _reports.RunWorkbookAsync(period.Value);
        return book.IsSuccess
            ? File(book.Value.Content, book.Value.ContentType,
                book.Value.FileName)
            : NotFound();
    }

    // POST: it DOES something. A link (GET) could be followed by a search
    // robot, a preview or a mail scanner - and sixteen people get e-mail.
    [HttpPost("{month:length(7)}/email")]
    public async Task<IActionResult> Email(string month)
    {
        Result<PayPeriod> period = PayPeriod.Parse(month);
        if (!period.IsSuccess)
        {
            return NotFound();
        }
        Result<MailSummary> done = await _mail.SendMonthAsync(period.Value);
        if (!done.IsSuccess)
        {
            return NotFound();
        }
        TempData["Message"] = Report(done.Value);
        return RedirectToAction(nameof(Details), new { month });
    }

    // "Sent 13. No e-mail address: CW002, SF003."
    private static string Report(MailSummary done)
    {
        string text = $"Sent {done.Sent}.";
        if (done.NoAddress.Count > 0)
        {
            text += $" No e-mail address: {string.Join(", ", done.NoAddress)}.";
        }
        if (done.Failed.Count > 0)
        {
            text += " Not sent, try again later: " +
                $"{string.Join(", ", done.Failed)}.";
        }
        return text;
    }
}
