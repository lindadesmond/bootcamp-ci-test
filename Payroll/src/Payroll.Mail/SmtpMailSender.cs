using System.Net.Sockets;
using MailKit;
using MailKit.Net.Smtp;
using MailKit.Security;
using MimeKit;
using Payroll.Domain;

namespace Payroll.Mail;

// Production: hands each message to a mail server with MailKit (Week 13).
// One connection for each message: simple, and good enough for a few
// hundred. "Sent" means the server ACCEPTED it, not that anybody read it.
public sealed class SmtpMailSender : IMailSender
{
    private readonly MailOptions _options;

    public SmtpMailSender(MailOptions options)
    {
        _options = options;
    }

    public async Task SendAsync(OutgoingMail mail,
        CancellationToken cancellationToken = default)
    {
        using MimeMessage message = MailMessages.Build(mail, _options);
        // Two classes are called SmtpClient: this is MailKit's
        using SmtpClient client = new() { Timeout = 15_000 };
        try
        {
            await client.ConnectAsync(_options.Host, _options.Port,
                Security(_options.Security), cancellationToken);
            if (!string.IsNullOrEmpty(_options.UserName))
            {
                await client.AuthenticateAsync(_options.UserName,
                    _options.Password ?? "", cancellationToken);
            }
            await client.SendAsync(message, cancellationToken);
            await client.DisconnectAsync(quit: true, cancellationToken);
        }
        catch (Exception ex) when (ex is CommandException
            or ProtocolException or SslHandshakeException
            or AuthenticationException or ServiceNotConnectedException
            or SocketException or IOException or TimeoutException
            or NotSupportedException)      // the server cannot encrypt
        {
            // MailKit's exceptions stop here: the rest of the program only
            // knows ours. The address stays out of the message - and so out
            // of the log.
            throw new MailNotSentException(
                $"the mail server did not take it ({ex.GetType().Name})", ex);
        }
    }

    // StartTls, not StartTlsWhenAvailable: if somebody in between removes
    // the encryption, we stop instead of sending payslips in the clear
    private static SecureSocketOptions Security(MailSecurity security) =>
        security switch
        {
            MailSecurity.Tls => SecureSocketOptions.SslOnConnect,
            MailSecurity.None => SecureSocketOptions.None,
            _ => SecureSocketOptions.StartTls,
        };
}
