using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Payroll.Domain;
using Payroll.Hosting;
using Payroll.Mvc.Auth;
using Payroll.Mvc.Models;

namespace Payroll.Mvc.Controllers;

//   /my-payslips               an employee's own payslips
//   /my-payslips/2027-03/pdf   one of them as a PDF (Week 13)
// There is no staff id in the address to change: it comes from the cookie's
// staff_id claim, which only the server can write.
[Authorize(Policy = Policies.OwnPay)]
[Route("my-payslips")]
public class MyPayslipsController : Controller
{
    private readonly EmployeeService _employees;
    private readonly ReportService _reports;

    public MyPayslipsController(EmployeeService employees,
        ReportService reports)
    {
        _employees = employees;
        _reports = reports;
    }

    private string StaffId => User.FindFirstValue(PayrollRoles.StaffIdClaim)!;

    [HttpGet("")]
    public async Task<IActionResult> Index()
    {
        Result<EmployeeProfile> profile = await _employees.FindAsync(StaffId);
        if (!profile.IsSuccess)
        {
            return NotFound();
        }
        Result<List<PayslipHistoryLine>> payslips =
            await _employees.PayslipsAsync(StaffId);
        return View(new EmployeeDetailsViewModel
        {
            Profile = profile.Value,
            Payslips = payslips.Value,
        });
    }

    // Only the month is in the address. Whose payslip: the cookie says.
    [HttpGet("{month:length(7)}/pdf")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> Pdf(string month)
    {
        Result<PayPeriod> period = PayPeriod.Parse(month);
        if (!period.IsSuccess)
        {
            return NotFound();
        }
        Result<ReportFile> pdf = await _reports.PayslipPdfAsync(StaffId,
            period.Value);
        return pdf.IsSuccess
            ? File(pdf.Value.Content, pdf.Value.ContentType,
                pdf.Value.FileName)
            : NotFound();
    }
}
