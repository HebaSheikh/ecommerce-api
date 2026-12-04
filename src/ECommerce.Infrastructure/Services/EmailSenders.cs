using ECommerce.Core.Interfaces;
using System.Net.Mail;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace ECommerce.Infrastructure.Services;

/// <summary>
/// Default "email" transport: writes each message as an .eml file into a local outbox directory
/// (Email:OutboxPath, default "email-outbox"). Nothing is ever sent anywhere, which is exactly what
/// a demo should do. Open the files in any mail client to see what a real email would look like.
/// </summary>
public class FileEmailSender : IEmailSender
{
    private readonly string _outbox;
    private readonly ILogger<FileEmailSender> _logger;

    public FileEmailSender(IConfiguration config, ILogger<FileEmailSender> logger)
    {
        _outbox = config["Email:OutboxPath"] ?? "email-outbox";
        _logger = logger;
    }

    public Task SendAsync(string toEmail, string subject, string body)
    {
        Directory.CreateDirectory(_outbox);
        var file = Path.Combine(_outbox, $"{DateTime.UtcNow:yyyyMMdd-HHmmss-fff}-{Guid.NewGuid():N}.eml");
        var safeTo = toEmail.Replace("\r", "").Replace("\n", "");
        var safeSubject = subject.Replace("\r", " ").Replace("\n", " ");
        return File.WriteAllTextAsync(file,
            $"From: no-reply@ecommerce.demo\r\nTo: {safeTo}\r\nSubject: {safeSubject}\r\nContent-Type: text/plain; charset=utf-8\r\n\r\n{body}");
    }
}

/// <summary>
/// Real SMTP transport, used only when Email:Transport is "Smtp". Host, port, username and password come
/// from configuration (environment variables or user secrets) - there are no credentials in the repository.
/// Point it at your own SMTP server or a capture tool such as Papercut/Mailpit; do not use it to email
/// real people from a demo.
/// </summary>
public class SmtpEmailSender : IEmailSender
{
    private readonly IConfiguration _config;
    private readonly ILogger<SmtpEmailSender> _logger;

    public SmtpEmailSender(IConfiguration config, ILogger<SmtpEmailSender> logger)
    {
        _config = config;
        _logger = logger;
    }

    public async Task SendAsync(string toEmail, string subject, string body)
    {
        var host = _config["Email:Smtp:Host"] ?? throw new InvalidOperationException("Email:Smtp:Host is required for the SMTP transport.");
        var port = _config.GetValue("Email:Smtp:Port", 25);
        var from = _config["Email:Smtp:From"] ?? "no-reply@ecommerce.demo";
        using var client = new SmtpClient(host, port);
        var user = _config["Email:Smtp:User"];
        if (!string.IsNullOrEmpty(user))
            client.Credentials = new System.Net.NetworkCredential(user, _config["Email:Smtp:Password"]);
        using var message = new MailMessage(from, toEmail, subject, body);
        await client.SendMailAsync(message);
        _logger.LogInformation("SMTP email to {To}: {Subject}", toEmail, subject);
    }
}
