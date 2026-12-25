using System.Diagnostics;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using Payroll.Domain;
using Payroll.Hosting;
using Payroll.Mvc.Models;

namespace Payroll.Mvc.Controllers;

// Home uses the CONVENTIONAL route from PayrollMvc.cs:
//   /                  -> Home.Index
//   /Home/Status/404   -> Home.Status(code: 404)
public class HomeController : Controller
{
    private readonly PayrollService _payroll;
    private readonly EmployeeService _employees;
    private readonly PayrollOptions _options;

    public HomeController(PayrollService payroll, EmployeeService employees,
        IOptions<PayrollOptions> options)
    {
        _payroll = payroll;
        _employees = employees;
        _options = options.Value;
    }

    // GET /   Everyone signed in lands here; what they see depends on who
    // they are. An employee has one page, so they go straight to it.
    public async Task<IActionResult> Index()
    {
        if (User.IsInRole(PayrollRoles.Employee))
        {
            return RedirectToAction("Index", "MyPayslips");
        }
        bool seesRuns = User.IsInRole(PayrollRoles.Payroll);
        List<MonthTotals> runs = seesRuns
            ? await _payroll.RecentRunsAsync() : [];
        IReadOnlyList<string> departments =
            await _employees.DepartmentsAsync();
        return View(new HomeViewModel
        {
            Employer = _options.Employer,
            Employees = await _employees.CountAsync(),
            Departments = departments.Count,
            SeesRuns = seesRuns,
            LatestRun = runs.LastOrDefault(),
        });
    }

    // GET /Home/Status/404 - run again by UseStatusCodePagesWithReExecute.
    // The status code stays what it was (404), only the body is this page.
    [AllowAnonymous]
    // Week 14: it runs again with the method of the request that failed. A
    // refused POST would fail the token check HERE too, and the person would
    // see an empty page: so this page does not ask for one.
    [IgnoreAntiforgeryToken]
    public IActionResult Status(int id)
    {
        return View(new StatusViewModel { Code = id });
    }

    [AllowAnonymous]
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None,
        NoStore = true)]
    public IActionResult Error()
    {
        return View(new ErrorViewModel
        {
            RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier,
        });
    }
}
