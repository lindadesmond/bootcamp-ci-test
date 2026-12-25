using System.Net.Mail;

namespace Payroll.Domain;

// Week 13: a message we want to send, and the port that sends it.
// Payroll.Mail answers it: with a folder while developing, with SMTP (the
// protocol mail servers speak) in production.
public sealed record OutgoingMail(string To, string Subject, string Text,
    MailFile? Attachment = null);

public sealed record MailFile(string FileName, string ContentType,
    byte[] Content);

public interface IMailSender
{
    // Throws MailNotSentException when the message could not be handed over
    Task SendAsync(OutgoingMail mail,
        CancellationToken cancellationToken = default);
}

// The mail server is down, or refused this address. The caller decides what
// that means: one failed address must not stop everybody's payslip.
public sealed class MailNotSentException : Exception
{
    public MailNotSentException(string message, Exception? inner = null)
        : base(message, inner)
    {
    }
}

public static class EmailAddress
{
    public const int MaxLength = 100;

    // One plain address: amaka@example.com. Not "Amaka <amaka@...>", not
    // two addresses, no line break (that could smuggle in more headers).
    public static bool IsValid(string? text) =>
        text is not null && text.Length <= MaxLength
        && MailAddress.TryCreate(text, out MailAddress? address)
        && address.Address == text
        && address.Host.Contains('.');
}

// Someone whose payslip has not been sent yet. Email is null: no address.
public record PayslipRecipient(string StaffId, string Name, string? Email);

// A port: which payslips have been e-mailed. Payroll.Data answers it.
public interface IPayslipMailLog
{
    Task<List<PayslipRecipient>> NotYetSentAsync(PayPeriod period);

    Task RecordSentAsync(PayPeriod period, string staffId, DateTime sentAt);
}
