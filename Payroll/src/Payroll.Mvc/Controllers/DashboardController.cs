using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Payroll.Domain;
using Payroll.Hosting;
using Payroll.Mvc.Auth;
using Payroll.Mvc.Models;

namespace Payroll.Mvc.Controllers;

//   /dashboard                  -> Index: the page, with the latest month
//   /dashboard?month=2027-02    -> Index: the page, with February
//   /dashboard/month/2027-02    -> Month: only the part that changes, for
//                                  dashboard.js
//   POST /dashboard/refresh      -> forget the figures kept in memory
// Week 12: pay figures, so for the Payroll role only
[Authorize(Policy = Policies.ReadPay)]
[Route("dashboard")]
public class DashboardController : Controller
{
    private readonly PayrollService _payroll;

    public DashboardController(PayrollService payroll)
    {
        _payroll = payroll;
    }

    [HttpGet("")]
    public async Task<IActionResult> Index(string? month)
    {
        DashboardViewModel? model = await ModelForAsync(month);
        return model is null ? NotFound() : View(model);
    }

    // PartialView: the same _Month.cshtml, WITHOUT the layout around it
    [HttpGet("month/{month:length(7)}")]
    public async Task<IActionResult> Month(string month)
    {
        DashboardViewModel? model = await ModelForAsync(month);
        return model is null ? NotFound() : PartialView("_Month", model);
    }

    // POST: it changes something, if only our memory. The anti-forgery token
    // comes in a header from dashboard.js, or in the form without JavaScript.
    [HttpPost("refresh")]
    public IActionResult Refresh()
    {
        _payroll.ForgetFigures();
        return Request.Headers.XRequestedWith == "XMLHttpRequest"
            ? NoContent()
            : RedirectToAction(nameof(Index));
    }

    // Null: not a month, or a month that was not paid
    private async Task<DashboardViewModel?> ModelForAsync(string? month)
    {
        PayPeriod? period = null;
        if (month is not null)
        {
            Result<PayPeriod> parsed = PayPeriod.Parse(month);
            if (!parsed.IsSuccess)
            {
                return null;
            }
            period = parsed.Value;
        }
        Result<MonthDashboard> found = await _payroll.DashboardAsync(period);
        return found.IsSuccess ? DashboardViewModel.From(found.Value) : null;
    }
}
