using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Payroll.Domain;
using Payroll.Hosting;
using Payroll.Mvc.Auth;
using Payroll.Mvc.Models;

namespace Payroll.Mvc.Controllers;

// Week 13: the papers in an employee's file. HR only.
//   /employees/SF001/documents             GET  the list and the form
//                                          POST a new file
//   /employees/SF001/documents/7           GET  download
//   /employees/SF001/documents/7/delete    POST
[Authorize(Policy = Policies.ChangeStaff)]
[Route("employees/{id:length(5)}/documents")]
public class DocumentsController : Controller
{
    // What the server will READ. More than our 2 MB rule, so that a 3 MB
    // file gets a friendly message; far less than a disk can hold.
    private const long MaxRequestBytes = 10 * 1024 * 1024;

    private readonly EmployeeService _employees;
    private readonly DocumentService _documents;

    public DocumentsController(EmployeeService employees,
        DocumentService documents)
    {
        _employees = employees;
        _documents = documents;
    }

    [HttpGet("")]
    public Task<IActionResult> Index(string id) => PageAsync(id, new());

    [HttpPost("")]
    [RequestSizeLimit(MaxRequestBytes)]
    public async Task<IActionResult> Index(string id, UploadForm form)
    {
        if (ModelState.IsValid)
        {
            await using Stream content = form.File!.OpenReadStream();
            Result<EmployeeDocument> added = await _documents.AddAsync(id,
                new DocumentUpload(form.File.FileName, form.File.Length,
                    content, form.Kind!.Value),
                User.Identity!.Name!);
            if (added.IsSuccess)
            {
                TempData["Message"] = $"Added {added.Value.FileName}";
                return RedirectToAction(nameof(Index), new { id });
            }
            string message = added.Error!.Message;
            ModelState.AddModelError(nameof(UploadForm.File),
                char.ToUpperInvariant(message[0]) + message[1..]);
        }
        return await PageAsync(id, form);
    }

    [HttpGet("{documentId:int}")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> Download(string id, int documentId)
    {
        Result<OpenDocument> found = await _documents.OpenAsync(id,
            documentId);
        if (!found.IsSuccess)
        {
            return NotFound();
        }
        // "Believe the content type I send, do not guess another"
        Response.Headers.XContentTypeOptions = "nosniff";
        // With a file name, File() says "attachment": the browser saves the
        // file and does not open it as a page of OUR site. ASP.NET Core
        // closes the stream when it has been sent.
        EmployeeDocument document = found.Value.Document;
        return File(found.Value.Content, document.ContentType,
            document.FileName);
    }

    [HttpPost("{documentId:int}/delete")]
    public async Task<IActionResult> Delete(string id, int documentId)
    {
        Result<EmployeeDocument> deleted = await _documents.DeleteAsync(id,
            documentId);
        if (!deleted.IsSuccess)
        {
            return NotFound();
        }
        TempData["Message"] = $"Deleted {deleted.Value.FileName}";
        return RedirectToAction(nameof(Index), new { id });
    }

    private async Task<IActionResult> PageAsync(string id, UploadForm form)
    {
        Result<EmployeeProfile> person = await _employees.FindAsync(id);
        return person.IsSuccess
            ? View("Index", new DocumentsViewModel
            {
                Person = person.Value,
                Documents = await _documents.ListAsync(id),
                Form = form,
            })
            : NotFound();
    }
}
