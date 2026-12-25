namespace Payroll.Domain;

// A kind of file we accept: its extension, the content type WE will send
// when somebody downloads it, and the first bytes every such file has
public sealed record FileType(string Extension, string ContentType,
    byte[] Signature);

// What may be uploaded (Week 13). An ALLOW-list: what is not on it is
// refused. The browser also sends a content type - it is only what the
// sender claims, so it is not even looked at here.
public static class DocumentRules
{
    public const long MaxBytes = 2 * 1024 * 1024;      // 2 MB
    public const int MaxNameLength = 100;
    public const int SignatureLength = 8;              // the longest one

    // The error codes
    public const string EmptyCode = "document.empty";
    public const string TooBigCode = "document.tooBig";
    public const string TypeCode = "document.type";
    public const string ContentCode = "document.content";

    private static readonly byte[] Jpeg = [0xFF, 0xD8, 0xFF];

    public static readonly IReadOnlyList<FileType> Allowed =
    [
        new(".pdf", "application/pdf", "%PDF-"u8.ToArray()),
        new(".png", "image/png",
            [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]),
        new(".jpg", "image/jpeg", Jpeg),
        new(".jpeg", "image/jpeg", Jpeg),
    ];

    // The name, the size and the first bytes must all agree
    public static Result<FileType> Check(string fileName, long length,
        ReadOnlySpan<byte> firstBytes)
    {
        if (length == 0)
        {
            return Result<FileType>.Failure(EmptyCode, "the file is empty");
        }
        if (length > MaxBytes)
        {
            return Result<FileType>.Failure(TooBigCode,
                $"the file is over {MaxBytes / 1024 / 1024} MB");
        }
        string extension = Path.GetExtension(fileName).ToLowerInvariant();
        FileType? type = Allowed.FirstOrDefault(
            t => t.Extension == extension);
        if (type is null)
        {
            return Result<FileType>.Failure(TypeCode,
                "only PDF, PNG and JPG files can be kept");
        }
        // cv.pdf that starts with "MZ" is a Windows program, not a PDF
        if (!firstBytes.StartsWith(type.Signature))
        {
            return Result<FileType>.Failure(ContentCode,
                "the file is not really a " +
                $"{extension[1..].ToUpperInvariant()} file");
        }
        return Result<FileType>.Success(type);
    }

    // The name to SHOW: without any folders ("C:\Users\me\cv.pdf" and
    // "../../cv.pdf" are both cv.pdf), no control characters, not too long
    public static string DisplayName(string fileName)
    {
        string name = fileName[(fileName.LastIndexOfAny(['/', '\\']) + 1)..];
        name = string.Concat(name.Where(c => !char.IsControl(c))).Trim();
        if (name.Length <= MaxNameLength)
        {
            return name;
        }
        string extension = Path.GetExtension(name);
        return name[..(MaxNameLength - extension.Length)] + extension;
    }
}
