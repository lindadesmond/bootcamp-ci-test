using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Payroll.Domain;
using Payroll.Hosting;
using Payroll.Mvc.Auth;
using Payroll.Mvc.Models;

namespace Payroll.Mvc.Controllers;

// ATTRIBUTE routes: the URL is written on the class and each action.
//   /employees                          -> Index (everyone, page 1)
//   /employees?department=Sales&page=2  -> Index, filtered
//   /employees/SF001                    -> Details("SF001")
// Week 10 Track A - the forms. GET shows a form; POST receives it:
//   /employees/new          GET Create, POST Create   (someone joins)
//   /employees/SF001/edit   GET Edit,   POST Edit     (correct details)
//   /employees/SF001/leave  GET Leave,  POST Leave    (someone leaves)
// After a successful POST: REDIRECT (Post/Redirect/Get), so a refresh does
// not post the form again; TempData carries the message to the next page.
// Thin: read the request, ask EmployeeService, choose a view.
// Week 11: HR and Payroll may read; only HR may change. An action's own
// [Authorize] is ADDED to the controller's: both must pass.
[Authorize(Policy = Policies.ReadStaff)]
[Route("employees")]
public class EmployeesController : Controller
{
    private readonly EmployeeService _employees;
    private readonly ReportService _reports;
    private readonly IAuthorizationService _authorization;

    public EmployeesController(EmployeeService employees,
        ReportService reports, IAuthorizationService authorization)
    {
        _employees = employees;
        _reports = reports;
        _authorization = authorization;
    }

    // Model binding fills the parameters from the query string by name;
    // "q" is short for the search text, as on most sites
    [HttpGet("")]
    public async Task<IActionResult> Index(string? department,
        [FromQuery(Name = "q")] string? search, int page = 1)
    {
        Result<Page<EmployeeSummary>> found =
            await _employees.SearchAsync(department, search, page);
        if (!found.IsSuccess)
        {
            return BadRequest();   // page=0, or search text far too long
        }
        IReadOnlyList<string> departments =
            await _employees.DepartmentsAsync();
        return View(new EmployeeListViewModel
        {
            Page = found.Value,
            Department = string.IsNullOrWhiteSpace(department)
                ? null : department.Trim(),
            Search = string.IsNullOrWhiteSpace(search) ? null : search.Trim(),
            Departments = departments
                .Select(d => new SelectListItem(d, d, d == department))
                .ToList(),
            CanChange = await MayAsync(Policies.ChangeStaff),
        });
    }

    // Week 12: one page of rows as JSON, for DataTables (employees.js). The
    // browser says which page, which order and which text; the DATABASE does
    // the paging, so 20 people or 20,000 cost the same.
    [HttpGet("rows")]
    public async Task<IActionResult> Rows(
        [FromQuery] DataTableRequest request, string? department,
        CancellationToken cancellationToken)
    {
        Result<Page<EmployeeSummary>> found = await _employees.SearchAsync(
            department, request.Search.Value, request.Page, request.Length,
            request.SortBy, request.Descending, cancellationToken);
        if (!found.IsSuccess)
        {
            return BadRequest();   // length=-1 ("all"), or 5,000 rows
        }
        return Json(new DataTableResponse<EmployeeRow>(request.Draw,
            RecordsTotal: await _employees.CountAsync(),
            RecordsFiltered: found.Value.TotalCount,
            Data: found.Value.Items.Select(EmployeeRow.From).ToList()));
    }

    // {id:length(5)} is a route CONSTRAINT: /employees/SF1 does not match
    // this action at all, so routing answers 404 before we are called
    [HttpGet("{id:length(5)}")]
    public async Task<IActionResult> Details(string id)
    {
        Result<EmployeeProfile> profile = await _employees.FindAsync(id);
        if (!profile.IsSuccess)
        {
            return NotFound();     // no such person, or not a staff id
        }
        // HR sees the person; only Payroll sees the payslips too
        bool mayReadPay = await MayAsync(Policies.ReadPay);
        return View(new EmployeeDetailsViewModel
        {
            Profile = profile.Value,
            Payslips = mayReadPay
                ? (await _employees.PayslipsAsync(id)).Value : null,
            LinkMonths = mayReadPay,
            CanChange = await MayAsync(Policies.ChangeStaff),
        });
    }

    // Week 13: anybody's payslip as a PDF, for the Payroll role
    [Authorize(Policy = Policies.ReadPay)]
    [HttpGet("{id:length(5)}/payslips/{month:length(7)}/pdf")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> PayslipPdf(string id, string month)
    {
        Result<PayPeriod> period = PayPeriod.Parse(month);
        if (!period.IsSuccess)
        {
            return NotFound();
        }
        Result<ReportFile> pdf = await _reports.PayslipPdfAsync(id,
            period.Value);
        return pdf.IsSuccess
            ? File(pdf.Value.Content, pdf.Value.ContentType,
                pdf.Value.FileName)
            : NotFound();
    }

    // Asks a policy about the person signed in, without refusing the page
    private async Task<bool> MayAsync(string policy) =>
        (await _authorization.AuthorizeAsync(User, policy)).Succeeded;

    // ---- someone joins ----

    [Authorize(Policy = Policies.ChangeStaff)]
    [HttpGet("new")]
    public async Task<IActionResult> Create() =>
        View(await WithDepartmentsAsync(new NewEmployeeForm
        {
            Kind = "Salaried",
        }));

    // The form's fields arrive as one object (model binding); the
    // attributes have already been checked into ModelState
    [Authorize(Policy = Policies.ChangeStaff)]
    [HttpPost("new")]
    public async Task<IActionResult> Create(NewEmployeeForm form)
    {
        if (ModelState.IsValid)
        {
            Result<EmployeeProfile> added =
                await _employees.AddAsync(form.ToNewEmployee());
            if (added.IsSuccess)
            {
                TempData["Message"] =
                    $"Added {added.Value.StaffId} {added.Value.Name}";
                return RedirectToAction(nameof(Details),
                    new { id = added.Value.StaffId });
            }
            // A rule only the service can check (the id is taken, the
            // month is paid): shown next to the field it is about
            ModelState.AddModelError(FieldFor(added.Error!, "HireDate"),
                Sentence(added.Error!.Message));
        }
        // Show the same form again, with what was typed and the errors
        return View(await WithDepartmentsAsync(form));
    }

    // Asked by the browser while the staff id is typed ([Remote] on
    // NewEmployeeForm.StaffId): true, or the message to show
    [Authorize(Policy = Policies.ChangeStaff)]
    [HttpGet("staff-id-free")]
    public async Task<IActionResult> StaffIdFree(string? staffId) =>
        staffId is not null && StaffId.IsValid(staffId)
            && (await _employees.FindAsync(staffId)).IsSuccess
            ? Json($"{staffId} is already taken")
            : Json(true);

    // ---- correcting details ----

    [Authorize(Policy = Policies.ChangeStaff)]
    [HttpGet("{id:length(5)}/edit")]
    public async Task<IActionResult> Edit(string id)
    {
        Result<EmployeeProfile> found = await _employees.FindAsync(id);
        if (!found.IsSuccess)
        {
            return NotFound();
        }
        return View(await WithDepartmentsAsync(
            EditEmployeeForm.From(found.Value)));
    }

    [Authorize(Policy = Policies.ChangeStaff)]
    [HttpPost("{id:length(5)}/edit")]
    public async Task<IActionResult> Edit(string id, EditEmployeeForm form)
    {
        switch (await SaveAsync(id, form))
        {
            case Saved.Yes:
                TempData["Message"] = $"Saved the changes to {id}";
                return RedirectToAction(nameof(Details), new { id });
            case Saved.NoSuchPerson:
                return NotFound();
            default:
                return View(await WithDepartmentsAsync(form));
        }
    }

    // ---- Week 12: the same form in a dialog on the list (edit-dialog.js).
    // The answers are pieces of a page, not pages: a form to put in the
    // dialog, or a status code that says "done".

    [Authorize(Policy = Policies.ChangeStaff)]
    [HttpGet("{id:length(5)}/edit-form")]
    public async Task<IActionResult> EditForm(string id)
    {
        Result<EmployeeProfile> found = await _employees.FindAsync(id);
        return found.IsSuccess
            ? PartialView("_EditForm", await WithDepartmentsAsync(
                EditEmployeeForm.From(found.Value)))
            : NotFound();
    }

    [Authorize(Policy = Policies.ChangeStaff)]
    [HttpPost("{id:length(5)}/edit-form")]
    public async Task<IActionResult> EditForm(string id,
        EditEmployeeForm form)
    {
        switch (await SaveAsync(id, form))
        {
            case Saved.Yes:
                return NoContent();                             // 204
            case Saved.NoSuchPerson:
                return NotFound();                              // 404
            default:
                // The form again, with what was typed and the messages
                Response.StatusCode =
                    StatusCodes.Status422UnprocessableEntity;   // 422
                return PartialView("_EditForm",
                    await WithDepartmentsAsync(form));
        }
    }

    private enum Saved { Yes, No, NoSuchPerson }

    // Both edit forms. No: ModelState says why.
    private async Task<Saved> SaveAsync(string id, EditEmployeeForm form)
    {
        form.StaffId = id;
        if (!ModelState.IsValid)
        {
            return Saved.No;
        }
        Result<EmployeeProfile> updated =
            await _employees.UpdateAsync(id, form.ToChanges());
        if (updated.IsSuccess)
        {
            return Saved.Yes;
        }
        if (updated.Error!.Code == EmployeeService.MissingCode)
        {
            return Saved.NoSuchPerson;
        }
        ModelState.AddModelError(FieldFor(updated.Error, ""),
            Sentence(updated.Error.Message));
        return Saved.No;
    }

    // ---- someone leaves: the record is kept, marked Exited ----

    [Authorize(Policy = Policies.ChangeStaff)]
    [HttpGet("{id:length(5)}/leave")]
    public async Task<IActionResult> Leave(string id)
    {
        Result<EmployeeProfile> found = await _employees.FindAsync(id);
        if (!found.IsSuccess)
        {
            return NotFound();
        }
        return View(new LeaveForm
        {
            StaffId = id,
            Name = found.Value.Name,
        });
    }

    [Authorize(Policy = Policies.ChangeStaff)]
    [HttpPost("{id:length(5)}/leave")]
    public async Task<IActionResult> Leave(string id, LeaveForm form)
    {
        Result<EmployeeProfile> found = await _employees.FindAsync(id);
        if (!found.IsSuccess)
        {
            return NotFound();
        }
        form.StaffId = id;
        form.Name = found.Value.Name;
        if (ModelState.IsValid)
        {
            Result<EmployeeProfile> left =
                await _employees.ExitAsync(id, form.LastDay!.Value);
            if (left.IsSuccess)
            {
                TempData["Message"] = $"{form.Name} left on " +
                    $"{form.LastDay:d MMMM yyyy}";
                return RedirectToAction(nameof(Details), new { id });
            }
            ModelState.AddModelError(FieldFor(left.Error!, "LastDay"),
                Sentence(left.Error!.Message));
        }
        return View(form);
    }

    // Which form field a service error belongs to ("" = the whole form)
    private static string FieldFor(Error error, string dateField) =>
        error.Code switch
        {
            EmployeeService.BadIdCode or EmployeeService.ExistsCode =>
                nameof(NewEmployeeForm.StaffId),
            EmployeeService.EmailCode => nameof(EmployeeFieldsForm.Email),
            EmployeeService.DepartmentCode =>
                nameof(EmployeeFieldsForm.Department),
            EmployeeService.PaidMonthCode or EmployeeService.ExitDateCode =>
                dateField,
            _ => "",
        };

    // The service's messages start in lower case (they also go in API
    // answers); on a page, a sentence starts with a capital
    private static string Sentence(string message) =>
        char.ToUpperInvariant(message[0]) + message[1..];

    // The drop-down's choices, with the posted one selected
    private async Task<T> WithDepartmentsAsync<T>(T form)
        where T : EmployeeFieldsForm
    {
        form.Departments = (await _employees.DepartmentsAsync())
            .Select(d => new SelectListItem(d, d))
            .ToList();
        return form;
    }
}
