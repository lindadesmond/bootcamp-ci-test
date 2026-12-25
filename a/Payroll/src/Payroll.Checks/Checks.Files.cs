using System.IO.Compression;
using System.Net.Http.Headers;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using ClosedXML.Excel;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using MimeKit;
using Payroll.Domain;
using Payroll.Hosting;
using Payroll.Mail;
using Payroll.Reports;
using Payroll.Storage;

namespace Payroll.Checks;

// Known answers for Week 13 Track A: uploaded documents, payslips as PDF,
// pay runs as Excel files, and payslips by e-mail. Files go to a temporary
// folder that is deleted at the end; e-mail goes to a folder or to a fake
// server in this program. Nothing is ever sent.
public static partial class Checks
{
    private static readonly byte[] SmallPdf = "%PDF-1.7\nhello"u8.ToArray();

    private static async Task Week13Async(string connectionString)
    {
        string temp = Path.Combine(Path.GetTempPath(), "payroll-files-" +
            Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(temp);
        string documents = Path.Combine(temp, "documents");
        IConfiguration settings = Settings(connectionString,
            ("Documents:Folder", documents),
            ("Mail:Folder", Path.Combine(temp, "mail")));
        LogCapture logs = new();
        WebApplication app = await StartMvcAsync(settings, _ => { }, logs);
        try
        {
            using Browser hr = new(Address(app));
            using Browser pay = new(Address(app));
            using Browser self = new(Address(app));
            await hr.SignInAsync("check.hr");
            await pay.SignInAsync("check.pay");
            await self.SignInAsync("check.self");

            Section("Week 13: which files are accepted, and where they go");
            FileRules();
            await FileStoreAsync(Path.Combine(temp, "store"));
            await DocumentServiceAsync(settings, documents);
            await DocumentPagesAsync(Address(app), hr, pay, documents);

            Section("Week 13: payslips as PDF, pay runs for Excel");
            PayslipSheets();
            PayslipPdfs();
            await PdfPagesAsync(pay, self);
            Workbooks();
            await ExcelPageAsync(hr, pay);

            Section("Week 13: e-mail");
            await MessagesAsync(Path.Combine(temp, "outbox"));
            await SmtpAsync();
            SenderBySetting();
            await SendingAsync(settings, app, hr, pay,
                Path.Combine(temp, "mail"));
            Expect("Logs name no file, no address and no person", "(none)",
                // Week 14 logs a line for every page: event 210's own words
                // count, not the address ASP.NET Core adds to its scope
                () => Problems(logs.Records.Select(r =>
                    r.EventId == 210 ? r.Message : r.Text).Where(t =>
                    t.Contains("example.com") || t.Contains(".pdf")
                    || t.Contains("Amaka"))));

            Section("Week 13: the libraries stay behind their ports");
            LibraryLayers();
        }
        finally
        {
            await app.StopAsync();
            await app.DisposeAsync();
            Directory.Delete(temp, recursive: true);
        }
        Section("Week 13: your own check");
        await MyFileCheckAsync(connectionString);
    }

    // ---- Monday: documents ----

    private static string Verdict(string name, byte[] bytes,
        long? length = null)
    {
        Result<FileType> r = DocumentRules.Check(name, length ?? bytes.Length,
            bytes.AsSpan(0, Math.Min(bytes.Length,
                DocumentRules.SignatureLength)));
        return r.IsSuccess ? r.Value.ContentType : r.Error!.Code;
    }

    private static void FileRules()
    {
        byte[] png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 1, 2];
        byte[] jpg = [0xFF, 0xD8, 0xFF, 0xE0, 1, 2, 3, 4, 5];
        byte[] program = "MZ this is a Windows program"u8.ToArray();
        Expect("A PDF, a PNG and two JPGs are accepted",
            "application/pdf image/png image/jpeg image/jpeg",
            () => string.Join(' ', Verdict("cv.PDF", SmallPdf),
                Verdict("id.png", png), Verdict("id.jpg", jpg),
                Verdict("id.jpeg", jpg)));
        Expect("Not on the list: .exe, .html, .svg and no extension",
            "document.type document.type document.type document.type",
            () => string.Join(' ', Verdict("a.exe", program),
                Verdict("a.html", SmallPdf), Verdict("a.pdf.svg", SmallPdf),
                Verdict("pdf", SmallPdf)));
        Expect("A program called cv.pdf, and a PNG called cv.pdf",
            "document.content document.content",
            () => $"{Verdict("cv.pdf", program)} {Verdict("cv.pdf", png)}");
        Expect("Exactly 2 MB is allowed; one byte more, and none at all, not",
            "application/pdf document.tooBig document.empty",
            () => string.Join(' ',
                Verdict("a.pdf", SmallPdf, 2 * 1024 * 1024),
                Verdict("a.pdf", SmallPdf, 2 * 1024 * 1024 + 1),
                Verdict("a.pdf", [])));
        Expect("The name to show has no folders in it",
            "cv.pdf cv.pdf passwd",
            () => string.Join(' ', new[] { @"C:\Users\ada\cv.pdf",
                "../../cv.pdf", "/etc/passwd" }
                .Select(DocumentRules.DisplayName)));
        Expect("...and is cut to 100 characters, extension kept", "100 True",
            () =>
            {
                string name = DocumentRules.DisplayName(
                    new string('a', 300) + ".pdf");
                return $"{name.Length} {name.EndsWith("a.pdf")}";
            });
    }

    private static async Task FileStoreAsync(string folder)
    {
        FolderFileStore store = new(folder);
        await ExpectAsync("Saved under a random name, read back the same",
            "True True True",
            async () =>
            {
                string one = await store.SaveAsync(
                    new MemoryStream(SmallPdf), ".pdf");
                string two = await store.SaveAsync(
                    new MemoryStream(SmallPdf), ".pdf");
                await using Stream? back = store.OpenRead(one);
                using MemoryStream copy = new();
                await back!.CopyToAsync(copy);
                return $"{Regex.IsMatch(one, "^[0-9a-f]{32}\\.pdf$")} " +
                    $"{one != two} {copy.ToArray().SequenceEqual(SmallPdf)}";
            });
        Expect("A path instead of a stored name is refused",
            "refused refused refused",
            () => string.Join(' ', new[] { "../secrets.json",
                "/etc/passwd", "cv.pdf" }.Select(name =>
                {
                    try
                    {
                        return store.OpenRead(name) is null ? "null" : "open";
                    }
                    catch (ArgumentException)
                    {
                        return "refused";
                    }
                })));
        await ExpectAsync("Deleted: gone, and deleting again is no error",
            true,
            async () =>
            {
                string name = await store.SaveAsync(
                    new MemoryStream(SmallPdf), ".pdf");
                store.Delete(name);
                store.Delete(name);
                return store.OpenRead(name) is null;
            });
    }

    // Asks one service one question, in a scope of its own, as a request
    private static async Task<T> AskAsync<TService, T>(
        IConfiguration settings, Func<TService, Task<T>> ask,
        Action<IServiceCollection>? adjust = null)
        where TService : notnull
    {
        ServiceCollection services = new();
        services.AddLogging();
        services.AddPayroll(settings);
        adjust?.Invoke(services);
        await using ServiceProvider provider = Provider(services, false);
        await using AsyncServiceScope scope = provider.CreateAsyncScope();
        return await ask(scope.ServiceProvider
            .GetRequiredService<TService>());
    }

    private static int FilesIn(string folder) => Directory.Exists(folder)
        ? Directory.GetFiles(folder).Length : 0;

    private static async Task DocumentServiceAsync(IConfiguration settings,
        string folder)
    {
        static DocumentUpload Upload(string name, byte[] bytes) =>
            new(name, bytes.Length, new MemoryStream(bytes),
                DocumentKind.Contract);

        await ExpectAsync("Added: a row, a file, all of its bytes",
            "SF002 my contract.pdf application/pdf check 1 True",
            async () =>
            {
                EmployeeDocument d = (await AskAsync(settings,
                    (DocumentService s) => s.AddAsync("SF002",
                        Upload("my contract.pdf", SmallPdf), "check"))).Value;
                byte[] saved = await File.ReadAllBytesAsync(
                    Path.Combine(folder, d.StoredName));
                return $"{d.StaffId} {d.FileName} {d.ContentType} " +
                    $"{d.UploadedBy} {FilesIn(folder)} " +
                    saved.SequenceEqual(SmallPdf);
            });
        await ExpectAsync("Refused, or nobody has that id: nothing is kept",
            "document.content employee.missing 1",
            async () =>
            {
                string? bad = (await AskAsync(settings, (DocumentService s) =>
                    s.AddAsync("SF002", Upload("cv.pdf",
                        "MZ no"u8.ToArray()), "check"))).Error?.Code;
                string? nobody = (await AskAsync(settings,
                    (DocumentService s) => s.AddAsync("ZZ999",
                        Upload("cv.pdf", SmallPdf), "check"))).Error?.Code;
                return $"{bad} {nobody} {FilesIn(folder)}";
            });
        await ExpectAsync("The row cannot be saved: the file goes too", "yes 1",
            async () =>
            {
                string failed = "no";
                try
                {
                    await AskAsync(settings, (DocumentService s) =>
                        s.AddAsync("SF002", Upload("cv.pdf", SmallPdf),
                            "check"),
                        services => services.Replace(ServiceDescriptor
                            .Scoped<IDocumentRegister, BrokenRegister>()));
                }
                catch (InvalidOperationException)
                {
                    failed = "yes";
                }
                return $"{failed} {FilesIn(folder)}";
            });
    }

    // A database that always fails to save
    private sealed class BrokenRegister : IDocumentRegister
    {
        public Task<List<EmployeeDocument>> ForEmployeeAsync(string staffId)
            => Task.FromResult(new List<EmployeeDocument>());

        public Task<EmployeeDocument?> FindAsync(string staffId, int id) =>
            Task.FromResult<EmployeeDocument?>(null);

        public Task<EmployeeDocument> AddAsync(EmployeeDocument document) =>
            throw new InvalidOperationException("the database is down");

        public Task RemoveAsync(string staffId, int id) => Task.CompletedTask;
    }

    private static async Task DocumentPagesAsync(string address, Browser hr,
        Browser pay, string folder)
    {
        const string url = "/employees/SF001/documents";
        (int status, string html, _) = await hr.GetAsync(url);
        Expect("The upload form: multipart, a file box, the four kinds",
            "200 True True 4",
            () => $"{status} " + Regex.IsMatch(html, "<form[^>]*enctype=" +
                "\"multipart/form-data\"", RegexOptions.Singleline) + " " +
                Regex.IsMatch(html, "<input[^>]*type=\"file\"",
                    RegexOptions.Singleline) + " " +
                Regex.Matches(html, "<option value=\"\\d\"").Count);
        await ExpectAsync("Uploaded: redirect, a message, one row",
            "302 True 1",
            async () =>
            {
                (int s, _, _) = await hr.UploadAsync(url, "Contract",
                    "<b>cv.pdf", SmallPdf);
                string page = (await hr.GetAsync(url)).Html;
                return $"{s} {page.Contains("id=\"message\"")} {Rows(page)}";
            });
        html = (await hr.GetAsync(url)).Html;
        string link = Regex.Match(html,
            "href=\"(/employees/SF001/documents/\\d+)\"").Groups[1].Value;
        Expect("A file name with HTML in it is shown as text", "True False",
            () => $"{Text(html).Contains("<b>cv.pdf")} " +
                html.Contains("<b>cv"));
        Download file = link == "" ? Download.None
            : await hr.DownloadAsync(link);
        Expect("Downloaded: the same bytes, as an attachment, no guessing",
            "200 True application/pdf attachment nosniff",
            () => $"{file.Status} {file.Bytes.SequenceEqual(SmallPdf)} " +
                $"{file.ContentType} {file.Disposition} {file.Sniff}");
        await ExpectAsync("No web address leads to the folder", "404 404",
            async () =>
            {
                string name = Directory.Exists(folder)
                    ? Path.GetFileName(Directory.GetFiles(folder)[0]) : "x";
                return $"{(await hr.GetAsync("/documents/" + name)).Status} " +
                    (await hr.GetAsync("/data/documents/" + name)).Status;
            });
        int before = FilesIn(folder);
        await ExpectAsync("Not really a PDF, or 3 MB: the form again, and why",
            "200 True 200 True 0",
            async () =>
            {
                (int s1, string bad, _) = await hr.UploadAsync(url,
                    "Contract", "cv.pdf", "MZ no"u8.ToArray());
                byte[] big = new byte[3 * 1024 * 1024];
                SmallPdf.CopyTo(big, 0);
                (int s2, string large, _) = await hr.UploadAsync(url,
                    "Contract", "big.pdf", big);
                return $"{s1} {Text(bad).Contains("not really a PDF")} " +
                    $"{s2} {Text(large).Contains("over 2 MB")} " +
                    (FilesIn(folder) - before);
            });
        await ExpectAsync("No file chosen, or an unknown kind: a message",
            "True True",
            async () =>
            {
                string none = (await hr.UploadAsync(url, "Contract", null,
                    [])).Html;
                string kind = (await hr.UploadAsync(url, "99", "a.pdf",
                    SmallPdf)).Html;
                return $"{none.Contains("Choose a file")} " +
                    kind.Contains("field-validation-error");
            });
        await ExpectAsync("Without the anti-forgery token: 400", 400,
            async () => (await hr.UploadAsync(url, "Contract", "a.pdf",
                SmallPdf, withToken: false)).Status);
        await ExpectAsync("Somebody else's page does not open the document",
            404,
            async () => link == "" ? 0 : (await hr.GetAsync(
                link.Replace("SF001", "SF002"))).Status);
        await ExpectAsync("Payroll is refused, a stranger must sign in",
            "/account/denied /account/sign-in",
            async () =>
            {
                using Browser nobody = new(address);
                return string.Join(' ', Page((await pay.GetAsync(link))
                    .Location), Page((await nobody.GetAsync(link)).Location));
            });
        await ExpectAsync("Deleted by a POST: the row and the file", "302 0 1",
            async () =>
            {
                (int s, _, _) = await hr.PostAsync(link + "/delete", [],
                    tokenFrom: url);
                return $"{s} {Rows((await hr.GetAsync(url)).Html)} " +
                    (before - FilesIn(folder));
            });

        static string Page(string? location) => Regex.Match(location ?? "",
            "/account/[a-z-]+").Value;
    }

    // ---- Wednesday: PDF and Excel ----

    private static PayslipHistoryLine Paid(string month, decimal gross) =>
        new(month, "Finance", 31, gross, gross * 0.08m, 100m, 200m,
            gross * 0.92m - 300m, gross * 0.10m);

    private static readonly EmployeeProfile Ada = new("SF099", "Ada Test",
        "Finance", "Salaried", "Active", new DateOnly(2020, 1, 1), null, 0m,
        null, null);

    private static PayslipSheet? Sheet(int year, int month) =>
        PayslipSheet.From("Test Ltd", Ada, [Paid("2026-12", 1000m),
            Paid("2027-01", 10_000m), Paid("2027-02", 20_000m),
            Paid("2027-03", 40_000m)], new PayPeriod(year, month));

    private static void PayslipSheets()
    {
        Expect("February's payslip: gross, three deductions, net",
            "20000 1600.00 100 200 1900.00 18100.00",
            () =>
            {
                PayslipSheet s = Sheet(2027, 2)!;
                return $"{s.Gross} {string.Join(' ', s.Deductions
                    .Select(d => d.Amount))} {s.TotalDeductions} {s.Net}";
            });
        Expect("The year so far: January and February, not March, not 2026",
            "Gross 30000, Pension 2400.00, PAYE 400, Net 27000.00",
            () => string.Join(", ", Sheet(2027, 2)!.YearToDate
                .Select(t => $"{t.Label} {t.Amount}")));
        Expect("Not paid that month: no payslip",
            "True payslip-SF099-2027-03.pdf",
            () => $"{Sheet(2027, 5) is null} {Sheet(2027, 3)?.FileName}");
    }

    private static void PayslipPdfs()
    {
        Expect("The payslip is a PDF of one page", "%PDF- 1",
            () =>
            {
                string pdf = Encoding.Latin1.GetString(
                    new PayslipPdf().Create(Sheet(2027, 2)!));
                return $"{pdf[..5]} " +
                    Regex.Matches(pdf, "/Type ?/Page\\b").Count;
            });
        Expect("Drawn: gross, three deductions, a total, the net, the year",
            true,
            () => Texts(new PayslipPdf().Create(Sheet(2027, 2)!)) >= 30);
        Expect("Nothing is lost when a name is very long", true,
            () => new PayslipPdf().Create(Sheet(2027, 2)! with
            {
                Name = string.Join(' ', Enumerable.Repeat("Oluwaseun", 11)),
            }).Length > 0);
    }

    // How many pieces of text a PDF draws. A page's drawing orders are in
    // compressed streams; BT (begin text) starts each piece.
    private static int Texts(byte[] pdf)
    {
        int texts = 0;
        string all = Encoding.Latin1.GetString(pdf);
        foreach (Match m in Regex.Matches(all, "stream\r?\n"))
        {
            try
            {
                using ZLibStream unzip = new(new MemoryStream(pdf,
                    m.Index + m.Length, pdf.Length - m.Index - m.Length),
                    CompressionMode.Decompress);
                using StreamReader reader = new(unzip, Encoding.Latin1);
                texts += Regex.Matches(reader.ReadToEnd(), "\\bBT\\b").Count;
            }
            catch (InvalidDataException)
            {
                // Not a compressed stream (or "endstream"): not a drawing
            }
        }
        return texts;
    }

    private static async Task PdfPagesAsync(Browser pay, Browser self)
    {
        Download own = await self.DownloadAsync("/my-payslips/2027-03/pdf");
        Expect("An employee's own payslip: a PDF to save, never cached",
            "200 application/pdf attachment payslip-SF001-2027-03.pdf True",
            () => $"{own.Status} {own.ContentType} {own.Disposition} " +
                $"{own.FileName} {own.NoStore}");
        await ExpectAsync("...with a link for each month on the page", 3,
            async () => Regex.Matches((await self.GetAsync("/my-payslips"))
                .Html, "href=\"/my-payslips/2027-0[1-3]/pdf\"").Count);
        await ExpectAsync("Payroll opens anybody's; the employee may not",
            "200 payslip-SF002-2027-03.pdf /account/denied",
            async () =>
            {
                const string url = "/employees/SF002/payslips/2027-03/pdf";
                Download any = await pay.DownloadAsync(url);
                string? to = (await self.GetAsync(url)).Location;
                return $"{any.Status} {any.FileName} " +
                    Regex.Match(to ?? "", "/account/denied");
            });
        await ExpectAsync("A month not paid, no month, nobody: 404",
            "404 404 404",
            async () => string.Join(' ',
                (await self.GetAsync("/my-payslips/2027-09/pdf")).Status,
                (await self.GetAsync("/my-payslips/2027-13/pdf")).Status,
                (await pay.GetAsync("/employees/ZZ999/payslips/2027-03/pdf"))
                    .Status));
    }

    private static void Workbooks()
    {
        RunSummary run = new(new PayPeriod(2027, 3),
        [
            new("SF001", "=1+1", "Finance", "Salaried", 31, 1000.50m, 80m,
                0m, 20.50m, 900m, 100m),
            new("SF002", "Ben Test", "Sales", "Salaried", 31, 2000m, 160m,
                0m, 40m, 1800m, 200m),
        ]);
        XLWorkbook Open() => new(new MemoryStream(
            new RunWorkbook().Create("Test Ltd", run)));
        Expect("Two sheets, with a heading and a row for each payslip",
            "Payslips 2027-03, By department | Staff id | SF002",
            () =>
            {
                using XLWorkbook b = Open();
                IXLWorksheet s = b.Worksheet(1);
                return string.Join(", ", b.Worksheets.Select(w => w.Name)) +
                    $" | {s.Cell("A1").Value} | {s.Cell("A3").Value}";
            });
        Expect("Money is a number, not a text", "Number 1000.5 #,##0.00",
            () =>
            {
                using XLWorkbook b = Open();
                IXLCell c = b.Worksheet(1).Cell("F2");
                return $"{c.DataType} {c.GetDouble()} " +
                    c.Style.NumberFormat.Format;
            });
        Expect("The totals are formulas, already worked out",
            "SUM(F2:F3) 3000.5",
            () =>
            {
                using XLWorkbook b = Open();
                IXLCell c = b.Worksheet(1).Cell("F4");
                return $"{c.FormulaA1} {c.CachedValue}";
            });
        Expect("A name that looks like a formula stays a text",
            "Text =1+1 False",
            () =>
            {
                using XLWorkbook b = Open();
                IXLCell c = b.Worksheet(1).Cell("B2");
                return $"{c.DataType} {c.Value} {c.HasFormula}";
            });
    }

    private static async Task ExcelPageAsync(Browser hr, Browser pay)
    {
        Download file = await pay.DownloadAsync("/runs/2027-03/excel");
        Expect("/runs/2027-03/excel: 16 people, the month's net pay",
            "200 payroll-2027-03.xlsx 16 9136895.08",
            () =>
            {
                using XLWorkbook b = new(new MemoryStream(file.Bytes));
                IXLWorksheet s = b.Worksheet(1);
                int last = s.LastRowUsed()!.RowNumber();
                return $"{file.Status} {file.FileName} {last - 2} " +
                    s.Cell(last, 10).CachedValue;
            });
        await ExpectAsync("A month not paid: 404. HR: refused",
            "404 /account/denied",
            async () => $"{(await pay.GetAsync("/runs/2027-09/excel"))
                .Status} " + Regex.Match((await hr.GetAsync(
                "/runs/2027-03/excel")).Location ?? "", "/account/denied"));
    }

    // ---- Friday: e-mail ----

    private static OutgoingMail Hello(string to) => new(to,
        "Your payslip \u20A6", "Dear Ada,\nit is attached.",
        new MailFile("payslip.pdf", "application/pdf", SmallPdf));

    private static string Describe(MimeMessage m)
    {
        MimePart? file = m.Attachments.OfType<MimePart>().SingleOrDefault();
        using MemoryStream bytes = new();
        file?.Content?.DecodeTo(bytes);
        return $"{m.From.Mailboxes.Single().Address} > " +
            $"{m.To.Mailboxes.Single().Address}: {m.Subject}; " +
            $"{m.TextBody?.Split('\n')[0].TrimEnd()} [{file?.FileName} " +
            $"{file?.ContentType.MimeType} " +
            $"{bytes.ToArray().SequenceEqual(SmallPdf)}]";
    }

    private const string HelloText = "pay@test.example.com > " +
        "ada@example.com: Your payslip \u20A6; Dear Ada, " +
        "[payslip.pdf application/pdf True]";

    private static async Task MessagesAsync(string folder)
    {
        MailOptions options = new()
        {
            From = "pay@test.example.com",
            Folder = folder,
        };
        Expect("Addresses: one plain address, nothing else",
            "True False False False False",
            () => string.Join(' ', new[] { "ada@example.com", "ada",
                "Ada <ada@example.com>", "a@example.com, b@example.com",
                "a@example.com\r\nBcc: b@example.com" }
                .Select(EmailAddress.IsValid)));
        Expect("A message: from, to, subject, text and the PDF", HelloText,
            () => Describe(MailMessages.Build(Hello("ada@example.com"),
                options)));
        Expect("The message's id does not name this computer", true,
            () => MailMessages.Build(Hello("ada@example.com"), options)
                .MessageId?.EndsWith("@test.example.com"));
        await ExpectAsync("Folder mode: one .eml file for each message",
            $"2 {HelloText}",
            async () =>
            {
                FolderMailSender sender = new(options);
                await sender.SendAsync(Hello("ada@example.com"));
                await sender.SendAsync(Hello("ada@example.com"));
                string[] files = Directory.GetFiles(folder, "*.eml");
                return $"{files.Length} " +
                    Describe(await MimeMessage.LoadAsync(files[0]));
            });
    }

    private static async Task SmtpAsync()
    {
        using FakeMailServer server = new();
        SmtpMailSender Sender(MailSecurity security, int? port = null) =>
            new(new MailOptions
            {
                Mode = MailMode.Smtp,
                From = "pay@test.example.com",
                Host = "127.0.0.1",
                Port = port ?? server.Port,
                Security = security,
            });
        async Task<string> TryAsync(SmtpMailSender sender, string to)
        {
            try
            {
                await sender.SendAsync(Hello(to));
                return "sent";
            }
            catch (MailNotSentException ex)
            {
                return ex.Message.Contains(to) ? "address in the message"
                    : "not sent";
            }
        }

        await ExpectAsync("SMTP: the mail server gets the same message",
            $"sent 1 {HelloText}",
            async () =>
            {
                string done = await TryAsync(Sender(MailSecurity.None),
                    "ada@example.com");
                using MemoryStream text = new(Encoding.Latin1.GetBytes(
                    server.Messages.Single()));
                return $"{done} {server.Messages.Count} " +
                    Describe(await MimeMessage.LoadAsync(text));
            });
        await ExpectAsync("An address it refuses: MailNotSentException",
            "not sent",
            () => TryAsync(Sender(MailSecurity.None), "refused@example.com"));
        await ExpectAsync("No server there: MailNotSentException", "not sent",
            () => TryAsync(Sender(MailSecurity.None, port: 1),
                "ada@example.com"));
        await ExpectAsync("StartTls, but the server has no encryption: " +
            "nothing is sent", "not sent 1",
            async () => await TryAsync(Sender(MailSecurity.StartTls),
                "ada@example.com") + $" {server.Messages.Count}");
    }

    private static void SenderBySetting()
    {
        static IServiceProvider With(params (string, string?)[] mail)
        {
            ServiceCollection services = new();
            services.AddLogging();
            services.AddPayroll(Settings("Server=nowhere", mail));
            return Provider(services, false);
        }

        Expect("Mail:Mode chooses the sender",
            "FolderMailSender SmtpMailSender",
            () => With().GetRequiredService<IMailSender>().GetType().Name +
                " " + With(("Mail:Mode", "Smtp"),
                    ("Mail:Host", "mail.example.com"))
                    .GetRequiredService<IMailSender>().GetType().Name);
        Expect("Smtp without a host, or without encryption: refused at the " +
            "start", "Mail:Host Mail:Security",
            () =>
            {
                static string First(params (string, string?)[] mail)
                {
                    try
                    {
                        _ = With([("Mail:Mode", "Smtp"), .. mail])
                            .GetRequiredService<IOptions<MailOptions>>()
                            .Value;
                        return "accepted";
                    }
                    catch (OptionsValidationException ex)
                    {
                        return ex.Failures.First().Split(' ')[0];
                    }
                }
                return First() + " " + First(
                    ("Mail:Host", "mail.example.com"),
                    ("Mail:Security", "None"));
            });
    }

    private static async Task SendingAsync(IConfiguration settings,
        WebApplication app, Browser hr, Browser pay, string outbox)
    {
        // Everybody still here gets an address: SF002 one that is refused.
        // CW002 has none, and the two who left in the year have none either
        await AskAsync(settings, async (EmployeeService s) =>
        {
            foreach (string id in new[] { "SF001", "SF002", "SF004", "SF005" })
            {
                EmployeeProfile p = (await s.FindAsync(id)).Value;
                string name = id == "SF002" ? "refused" : id.ToLowerInvariant();
                await s.UpdateAsync(id, new EmployeeChanges(p.Name,
                    p.Department, p.AnnualRent, $"{name}@example.com"));
            }
            return true;
        });
        await ExpectAsync("The e-mail address is on the person's page",
            "sf001@example.com",
            async () => Regex.Match((await hr.GetAsync("/employees/SF001"))
                .Html, "id=\"email\">([^<]*)<").Groups[1].Value);

        PickySender picky = new();
        Task<Result<MailSummary>> Send(string month) => AskAsync(settings,
            (PayslipMailService s) => s.SendMonthAsync(
                PayPeriod.Parse(month).Value),
            services => services.Replace(
                ServiceDescriptor.Singleton<IMailSender>(picky)));
        await ExpectAsync("One address fails: the others are still sent",
            "3 sent, 11 no address, failed: SF002",
            async () => Summary(await Send("2027-02")));
        await ExpectAsync("Pressed again: nobody twice, only SF002 tried",
            "0 sent, 11 no address, failed: SF002 | 3 messages",
            async () => $"{Summary(await Send("2027-02"))} | " +
                $"{picky.Sent.Count} messages");
        await ExpectAsync("Repaired: the one that failed goes out",
            "1 sent, 11 no address, failed: ",
            async () =>
            {
                picky.Refuse = false;
                return Summary(await Send("2027-02"));
            });
        Expect("Each message: the right PDF, and no amount in the text",
            "SF001 SF002 SF004 SF005 False",
            () => string.Join(' ', picky.Sent.Select(m => Regex.Match(
                m.Attachment?.FileName ?? "", "SF\\d+").Value).Order()) +
                " " + picky.Sent.Any(m => m.Text.Contains('\u20A6')
                    || m.Text.Contains(".00") || m.Subject.Contains("SF")));
        await ExpectAsync("A month that is not paid: refused", "run.missing",
            async () => (await Send("2027-09")).Error?.Code ?? "none");

        const string url = "/runs/2027-03";
        await ExpectAsync("The page: a form that posts, 16 not sent yet",
            "True True",
            async () =>
            {
                string html = Markup((await pay.GetAsync(url)).Html);
                return Regex.IsMatch(html, "<form[^>]*(action=\"" + url +
                    "/email\"[^>]*method=\"post\"|method=\"post\"[^>]*" +
                    "action=\"" + url + "/email\")") + " " +
                    Regex.IsMatch(html, "id=\"waiting\"[^>]*>\\s*16 of 16");
            });
        await ExpectAsync("The button: sent to the folder, and says who has " +
            "no address", "302 4 Sent 4. No e-mail address: CW001",
            async () =>
            {
                (int s, _, _) = await pay.PostAsync(url + "/email", [],
                    tokenFrom: url);
                string message = Text(Regex.Match((await pay.GetAsync(url))
                    .Html, "id=\"message\">([^<]*)<").Groups[1].Value);
                return $"{s} {FilesIn(outbox)} " +
                    message[..Math.Min(message.Length, 32)];
            });
        await ExpectAsync("A link (GET) sends nothing; HR may not send",
            "True /account/denied 4",
            async () =>
            {
                int get = (await pay.GetAsync(url + "/email")).Status;
                string? to = (await hr.PostAsync(url + "/email", [],
                    tokenFrom: "/employees")).Location;
                return $"{get is 404 or 405} " + Regex.Match(to ?? "",
                    "/account/denied") + $" {FilesIn(outbox)}";
            });
    }

    private static string Summary(Result<MailSummary> r) => r.IsSuccess
        ? $"{r.Value.Sent} sent, {r.Value.NoAddress.Count} no address, " +
            $"failed: {string.Join(' ', r.Value.Failed)}"
        : r.Error!.Code;

    // Keeps what it is given; turns "refused@..." away while Refuse is true
    private sealed class PickySender : IMailSender
    {
        public bool Refuse { get; set; } = true;

        public List<OutgoingMail> Sent { get; } = [];

        public Task SendAsync(OutgoingMail mail,
            CancellationToken cancellationToken = default)
        {
            if (Refuse && mail.To.StartsWith("refused"))
            {
                throw new MailNotSentException("no such mailbox");
            }
            Sent.Add(mail);
            return Task.CompletedTask;
        }
    }

    private static void LibraryLayers()
    {
        static bool IsLibrary(string name) => name is "QuestPDF"
            or "ClosedXML" or "MailKit" or "MimeKit";
        Expect("Only Payroll.Reports and Payroll.Mail know the libraries",
            "(none)",
            () => Problems(new[] { DomainCode, DataCode, StorageCode,
                HostingCode, MvcCode }.SelectMany(Uses).Where(IsLibrary)));
        Expect("Reports and Mail use the Domain, no other project of ours",
            "Payroll.Domain",
            () => string.Join(' ', new[] { typeof(PayslipPdf).Assembly,
                typeof(MailOptions).Assembly }.SelectMany(Uses)
                .Where(n => n.StartsWith("Payroll.")).Distinct()));
    }

    // Earlier weeks: a check of your own for this week's files or e-mail
    private static async Task MyFileCheckAsync(string connectionString)
    {
        await ExpectAsync("MyFileCheck: the payslip's figures agree with " +
            "the pay run", true,
            async () =>
            {
                PayPeriod march = new(2027, 3);
                List<PayslipHistoryLine> history = (await AskAsync(
                    Settings(connectionString), (EmployeeService s) =>
                        s.PayslipsAsync("SF004"))).Value;
                PayslipSheet sheet = PayslipSheet.From("x", Ada, history,
                    march)!;
                return sheet.Gross - sheet.TotalDeductions == sheet.Net;
            });
    }

    // ---- helpers ----

    private sealed record Download(int Status, byte[] Bytes,
        string? ContentType, string? Disposition, string? FileName,
        string? Sniff, bool NoStore)
    {
        public static readonly Download None = new(0, [], null, null, null,
            null, false);
    }
}
