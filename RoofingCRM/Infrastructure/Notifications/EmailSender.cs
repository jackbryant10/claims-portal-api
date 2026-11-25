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
