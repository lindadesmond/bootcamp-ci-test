using Microsoft.Extensions.Logging;
using Payroll.Domain;

namespace Payroll.Hosting;

// A file somebody wants to add, whatever sent it (a web form, a script)
public record DocumentUpload(string FileName, long Length, Stream Content,
    DocumentKind Kind);

// A file somebody may download. The caller disposes the stream.
public record OpenDocument(EmployeeDocument Document, Stream Content);

// The papers in an employee's file (Week 13): the rules, the folder and the
// table, in the right order.
public sealed class DocumentService
{
    public const string MissingCode = "document.missing";

    private readonly EmployeeService _employees;
    private readonly IDocumentRegister _register;
    private readonly IFileStore _files;
    private readonly TimeProvider _clock;
    private readonly ILogger<DocumentService> _logger;

    public DocumentService(EmployeeService employees,
        IDocumentRegister register, IFileStore files, TimeProvider clock,
        ILogger<DocumentService> logger)
    {
        _employees = employees;
        _register = register;
        _files = files;
        _clock = clock;
        _logger = logger;
    }

    public Task<List<EmployeeDocument>> ListAsync(string staffId) =>
        _register.ForEmployeeAsync(staffId);

    public async Task<Result<EmployeeDocument>> AddAsync(string staffId,
        DocumentUpload upload, string uploadedBy)
    {
        Result<EmployeeProfile> person = await _employees.FindAsync(staffId);
        if (!person.IsSuccess)
        {
            return Result<EmployeeDocument>.Failure(person.Error!);
        }

        // Read the first bytes, then go back to the start to save them too
        byte[] first = new byte[DocumentRules.SignatureLength];
        int read = await upload.Content.ReadAtLeastAsync(first, first.Length,
            throwOnEndOfStream: false);
        upload.Content.Position = 0;
        Result<FileType> type = DocumentRules.Check(upload.FileName,
            upload.Length, first.AsSpan(0, read));
        if (!type.IsSuccess)
        {
            Log.DocumentRefused(_logger, staffId, type.Error!.Code);
            return Result<EmployeeDocument>.Failure(type.Error);
        }

        // The file first, then the row: a row never points at nothing
        string storedName = await _files.SaveAsync(upload.Content,
            type.Value.Extension);
        try
        {
            EmployeeDocument added = await _register.AddAsync(new(0, staffId,
                upload.Kind, DocumentRules.DisplayName(upload.FileName),
                storedName, type.Value.ContentType, upload.Length,
                _clock.GetUtcNow().UtcDateTime, uploadedBy));
            Log.DocumentAdded(_logger, staffId, added.Id, added.Kind);
            return Result<EmployeeDocument>.Success(added);
        }
        catch
        {
            // The row was not saved, so nobody would ever find the file
            _files.Delete(storedName);
            throw;
        }
    }

    public async Task<Result<OpenDocument>> OpenAsync(string staffId, int id)
    {
        EmployeeDocument? found = await _register.FindAsync(staffId, id);
        Stream? content = found is null
            ? null : _files.OpenRead(found.StoredName);
        return content is null
            ? Result<OpenDocument>.Failure(MissingCode,
                $"{staffId} has no document {id}")
            : Result<OpenDocument>.Success(new OpenDocument(found!, content));
    }

    // The row first, then the file (the other way round than AddAsync, for
    // the same reason)
    public async Task<Result<EmployeeDocument>> DeleteAsync(string staffId,
        int id)
    {
        EmployeeDocument? found = await _register.FindAsync(staffId, id);
        if (found is null)
        {
            return Result<EmployeeDocument>.Failure(MissingCode,
                $"{staffId} has no document {id}");
        }
        await _register.RemoveAsync(staffId, id);
        _files.Delete(found.StoredName);
        Log.DocumentDeleted(_logger, staffId, id);
        return Result<EmployeeDocument>.Success(found);
    }
}
