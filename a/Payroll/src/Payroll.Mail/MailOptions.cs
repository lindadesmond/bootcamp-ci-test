namespace Payroll.Mail;

public enum MailMode
{
    Folder,     // each message is a file: for developing
    Smtp,       // a real mail server
}

public enum MailSecurity
{
    StartTls,   // port 587: starts plain, then MUST switch to encrypted
    Tls,        // port 465: encrypted from the first byte
    None,       // no encryption: only for a server on this computer
}

// The "Mail" section of the settings (Week 13). Payroll.Hosting reads and
// checks it. Host, UserName and Password come from user-secrets or
// environment variables - never from appsettings.json.
public sealed class MailOptions
{
    public const string Section = "Mail";

    public MailMode Mode { get; set; } = MailMode.Folder;
    public string From { get; set; } = "payroll@sahelfresh.example.com";
    public string FromName { get; set; } = "Sahel Fresh Foods payroll";

    public string Folder { get; set; } = "data/mail";       // Folder mode

    public string Host { get; set; } = "";                  // Smtp mode
    public int Port { get; set; } = 587;
    public MailSecurity Security { get; set; } = MailSecurity.StartTls;
    public string? UserName { get; set; }
    public string? Password { get; set; }
}
