using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Payroll.Domain;
using Payroll.Hosting;
using Payroll.Mvc.Auth;
using Payroll.Mvc.Models;

namespace Payroll.Mvc.Controllers;

//   /reports/annual-tax      -> the year of the latest paid month
//   /reports/annual-tax/2027 -> each person's gross, pension, NHF and PAYE
//                               of the year, for the annual PAYE return
// Week 14, for the Payroll role
[Authorize(Policy = Policies.ReadPay)]
[Route("reports")]
public class ReportsController : Controller
{
    private readonly PayrollService _payroll;
    private readonly ReportService _reports;

    public ReportsController(PayrollService payroll, ReportService reports)
    {
        _payroll = payroll;
        _reports = reports;
    }

    [HttpGet("annual-tax")]
    public async Task<IActionResult> Latest()
    {
        MonthTotals? latest = (await _payroll.RecentRunsAsync())
            .LastOrDefault();
        return latest is null
            ? NotFound()
            : RedirectToAction(nameof(AnnualTax),
                new { year = PayPeriod.Parse(latest.Month).Value.Start.Year });
    }

    [HttpGet("annual-tax/{year:int:range(2020,2100)}")]
    public async Task<IActionResult> AnnualTax(int year,
        CancellationToken cancellationToken)
    {
        List<AnnualTaxLine> lines =
            await _reports.AnnualTaxAsync(year, cancellationToken);
        return lines.Count == 0
            ? NotFound()
            : View(new AnnualTaxViewModel(year, lines));
    }
}
