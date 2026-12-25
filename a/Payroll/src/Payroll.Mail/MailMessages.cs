using MimeKit;
using MimeKit.Utils;
using Payroll.Domain;

namespace Payroll.Mail;

// Turns our OutgoingMail into a MimeMessage: the format every mail program
// understands (MIME). Both senders use it, so what you read in the folder
// is what the mail server would get.
public static class MailMessages
{
    public static MimeMessage Build(OutgoingMail mail, MailOptions options)
    {
        MimeMessage message = new();
        message.From.Add(new MailboxAddress(options.FromName, options.From));
        message.To.Add(MailboxAddress.Parse(mail.To));
        message.Subject = mail.Subject;
        // Every message has an id. Left alone, it would hold the name of
        // this computer; the sender's domain says no more than From does.
        message.MessageId = MimeUtils.GenerateMessageId(
            options.From.Split('@')[1]);

        BodyBuilder body = new() { TextBody = mail.Text };
        if (mail.Attachment is MailFile file)
        {
            body.Attachments.Add(file.FileName, file.Content,
                ContentType.Parse(file.ContentType));
        }
        message.Body = body.ToMessageBody();
        return message;
    }
}
