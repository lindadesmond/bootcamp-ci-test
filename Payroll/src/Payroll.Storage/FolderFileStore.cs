using System.Text.RegularExpressions;
using Payroll.Domain;

namespace Payroll.Storage;

// The adapter behind the IFileStore port (Week 13): files in one folder,
// OUTSIDE wwwroot, so no web address leads to them. The only way to a file
// is through a controller that asks who you are.
public sealed partial class FolderFileStore : IFileStore
{
    private readonly string _folder;

    public FolderFileStore(string folder)
    {
        _folder = Path.GetFullPath(folder);
    }

    public async Task<string> SaveAsync(Stream content, string extension)
    {
        // 32 random characters: nobody can guess the name, two files called
        // cv.pdf cannot overwrite each other, and nothing the sender typed
        // reaches the disk
        string storedName = Guid.NewGuid().ToString("N") + extension;
        string path = PathOf(storedName);
        Directory.CreateDirectory(_folder);
        // CreateNew: refuse to touch a file that is already there
        await using FileStream file = new(path, FileMode.CreateNew,
            FileAccess.Write);
        await content.CopyToAsync(file);
        return storedName;
    }

    public Stream? OpenRead(string storedName)
    {
        string path = PathOf(storedName);
        return File.Exists(path) ? File.OpenRead(path) : null;
    }

    // No error when it is not there: the result is the same
    public void Delete(string storedName)
    {
        string path = PathOf(storedName);
        if (File.Exists(path))
        {
            File.Delete(path);
        }
    }

    // Only names like the ones SaveAsync makes: "../appsettings.json" is
    // refused before it becomes a path
    private string PathOf(string storedName) =>
        StoredName().IsMatch(storedName)
            ? Path.Combine(_folder, storedName)
            : throw new ArgumentException("not a stored file's name",
                nameof(storedName));

    [GeneratedRegex(@"\A[0-9a-f]{32}\.(pdf|png|jpg|jpeg)\z")]
    private static partial Regex StoredName();
}
