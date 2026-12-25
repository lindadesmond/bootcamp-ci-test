namespace Payroll.Domain;

// Week 13: the papers kept with an employee's record. An enum, not a text:
// nobody can file something under a kind we did not think of.
public enum DocumentKind
{
    Contract,
    Identity,
    Certificate,
    Other,
}

// One file's row in the database. The file itself is in a folder, under
// StoredName: a name WE made. FileName is what the person called it - only
// ever shown, never used as a path.
public record EmployeeDocument(
    int Id,
    string StaffId,
    DocumentKind Kind,
    string FileName,
    string StoredName,
    string ContentType,
    long Length,
    DateTime UploadedAt,
    string UploadedBy);

// A port: the rows about the files. Payroll.Data answers it.
public interface IDocumentRegister
{
    Task<List<EmployeeDocument>> ForEmployeeAsync(string staffId);

    // Null unless this document belongs to THIS person
    Task<EmployeeDocument?> FindAsync(string staffId, int id);

    // Saves the row and hands it back with its new id
    Task<EmployeeDocument> AddAsync(EmployeeDocument document);

    Task RemoveAsync(string staffId, int id);
}

// A port: the files. Payroll.Storage answers it with a folder; a cloud store
// would be another adapter.
public interface IFileStore
{
    // Keeps the content under a new, random name and returns that name
    Task<string> SaveAsync(Stream content, string extension);

    // Null when there is no such file
    Stream? OpenRead(string storedName);

    void Delete(string storedName);
}
