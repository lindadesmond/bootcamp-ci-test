using MimeKit;
using Payroll.Domain;

namespace Payroll.Mail;

// Developing: nothing leaves this computer (Week 13). Each message becomes
// an .eml file in a folder; double-click one and your mail program shows it.
// No test can ever e-mail a real person.
public sealed class FolderMailSender : IMailSender
{
    private readonly MailOptions _options;

    public FolderMailSender(MailOptions options)
    {
        _options = options;
    }

    public async Task SendAsync(OutgoingMail mail,
        CancellationToken cancellationToken = default)
    {
        using MimeMessage message = MailMessages.Build(mail, _options);
        Directory.CreateDirectory(_options.Folder);
        string file = $"{DateTime.UtcNow:yyyyMMdd-HHmmss}-" +
            $"{Guid.NewGuid():N}.eml";
        await message.WriteToAsync(Path.Combine(_options.Folder, file),
            cancellationToken);
    }
}
