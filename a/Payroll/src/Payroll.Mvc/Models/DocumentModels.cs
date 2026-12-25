using System.ComponentModel.DataAnnotations;
using Payroll.Domain;

namespace Payroll.Mvc.Models;

// Week 13: what the upload form posts. IFormFile is the uploaded file: its
// FileName and ContentType are only what the SENDER says they are.
public sealed class UploadForm
{
    [Required(ErrorMessage = "Choose a file")]
    public IFormFile? File { get; set; }

    [Display(Name = "What is it?")]
    [Required(ErrorMessage = "Choose what it is")]
    [EnumDataType(typeof(DocumentKind))]
    public DocumentKind? Kind { get; set; }
}

public sealed class DocumentsViewModel
{
    public required EmployeeProfile Person { get; init; }
    public required List<EmployeeDocument> Documents { get; init; }
    public UploadForm Form { get; init; } = new();

    // 734003 bytes -> "717 KB"
    public static string Size(long bytes) =>
        $"{Math.Max(1, (bytes + 512) / 1024):N0} KB";
}
