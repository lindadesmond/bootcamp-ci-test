using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Payroll.Domain;

namespace Payroll.Data;

// The adapter behind the IDocumentRegister port (Week 13). Every question
// names the person AND the document: /employees/SF002/documents/7 finds
// nothing when document 7 is somebody else's.
internal sealed class DbDocumentRegister : IDocumentRegister
{
    private static readonly Expression<Func<EmployeeDocumentEntity,
        EmployeeDocument>> ToDocument = d => new EmployeeDocument(
            d.DocumentId, d.StaffId, d.Kind, d.FileName, d.StoredName,
            d.ContentType, d.Length, d.UploadedAt, d.UploadedBy);

    private readonly PayrollDbContext _db;

    public DbDocumentRegister(PayrollDbContext db)
    {
        _db = db;
    }

    public Task<List<EmployeeDocument>> ForEmployeeAsync(string staffId) =>
        _db.EmployeeDocuments.AsNoTracking()
            .Where(d => d.StaffId == staffId)
            .OrderBy(d => d.DocumentId)
            .Select(ToDocument)
            .ToListAsync();

    public Task<EmployeeDocument?> FindAsync(string staffId, int id) =>
        _db.EmployeeDocuments.AsNoTracking()
            .Where(d => d.StaffId == staffId && d.DocumentId == id)
            .Select(ToDocument)
            .SingleOrDefaultAsync();

    public async Task<EmployeeDocument> AddAsync(EmployeeDocument document)
    {
        EmployeeDocumentEntity row = new()
        {
            StaffId = document.StaffId,
            Kind = document.Kind,
            FileName = document.FileName,
            StoredName = document.StoredName,
            ContentType = document.ContentType,
            Length = document.Length,
            UploadedAt = document.UploadedAt,
            UploadedBy = document.UploadedBy,
        };
        _db.EmployeeDocuments.Add(row);
        await _db.SaveChangesAsync();
        return document with { Id = row.DocumentId };   // from SQL Server
    }

    public Task RemoveAsync(string staffId, int id) =>
        _db.EmployeeDocuments
            .Where(d => d.StaffId == staffId && d.DocumentId == id)
            .ExecuteDeleteAsync();
}
