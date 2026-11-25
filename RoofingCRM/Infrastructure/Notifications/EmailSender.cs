namespace RoofingCRM.Infrastructure.Notifications
{
    public class NotificationOptions
    {
        public const string Section = "Notifications";

        /// <summary>Team inbox told about new submissions.</summary>
        public string? TeamEmail { get; set; }

        /// <summary>Base URL of the Angular app, for links in emails.</summary>
        public string AppBaseUrl { get; set; } = "http://localhost:4200";
    }

    public interface IEmailSender
    {
        Task SendAsync(string to, string subject, string body, CancellationToken token);
    }

    /// <summary>
    /// Outgoing mail. With <see cref="SmtpHost"/> set the API sends through SMTP (any provider: SendGrid,
    /// Microsoft 365, Azure Communication Services, ... or Mailpit locally); without it emails are only
    /// written to the log. Put the password in appsettings.Local.json or a secret store, never in git.
    /// </summary>
    public class EmailOptions
    {
        public const string Section = "Email";

        /// <summary>Sender, e.g. "Roofing Claims &lt;no-reply@example.com&gt;".</summary>
        public string From { get; set; } = "Roofing Claims <no-reply@localhost>";

        public string? SmtpHost { get; set; }
        public int SmtpPort { get; set; } = 587;
        public string? SmtpUserName { get; set; }
        public string? SmtpPassword { get; set; }

        /// <summary>MailKit SecureSocketOptions: Auto, None, StartTls, StartTlsWhenAvailable or SslOnConnect.</summary>
        public string SmtpSecurity { get; set; } = "StartTls";

        public bool UseSmtp => !string.IsNullOrWhiteSpace(SmtpHost);
    }

    /// <summary>Sends plain-text email through the SMTP server in <see cref="EmailOptions"/>.</summary>
    public class SmtpEmailSender(Microsoft.Extensions.Options.IOptions<EmailOptions> options) : IEmailSender
    {
        private readonly EmailOptions _options = options.Value;

        public async Task SendAsync(string to, string subject, string body, CancellationToken token)
        {
            var message = new MimeKit.MimeMessage();
            message.From.Add(MimeKit.MailboxAddress.Parse(_options.From));
            message.To.Add(MimeKit.MailboxAddress.Parse(to));
            message.Subject = subject;
            message.Body = new MimeKit.TextPart("plain") { Text = body };

            using var client = new MailKit.Net.Smtp.SmtpClient();
            await client.ConnectAsync(_options.SmtpHost ?? throw new InvalidOperationException("Email:SmtpHost is not set."),
                _options.SmtpPort, Enum.Parse<MailKit.Security.SecureSocketOptions>(_options.SmtpSecurity, ignoreCase: true), token);
            if (!string.IsNullOrEmpty(_options.SmtpUserName))
                await client.AuthenticateAsync(_options.SmtpUserName, _options.SmtpPassword ?? "", token);
            await client.SendAsync(new MailKit.SendRequest(message), token);
            await client.DisconnectAsync(quit: true, token);
        }
    }

    /// <summary>Local-dev email sender: writes the message to the log instead of sending it.</summary>
    public class LoggingEmailSender(ILogger<LoggingEmailSender> logger) : IEmailSender
    {
        private readonly ILogger<LoggingEmailSender> _logger = logger;

        public Task SendAsync(string to, string subject, string body, CancellationToken token)
        {
            _logger.LogInformation("EMAIL (not sent) to {To}: {Subject}\n{Body}", to, subject, body);
            return Task.CompletedTask;
        }
    }
}
