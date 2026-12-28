using System.Net;
using System.Net.Mail;
using Chirp.Core;

namespace Chirp.Api;

/// <summary>
/// SMTP email sender configured through environment variables:
/// SMTP_HOST, SMTP_PORT (default 587), SMTP_USER, SMTP_PASS,
/// SMTP_FROM (defaults to SMTP_USER), SMTP_ENABLE_SSL (default true),
/// APP_URL (default the GitHub Pages site).
/// When SMTP is not configured, sending is a logged no-op.
/// </summary>
public sealed class SmtpEmailService : IEmailService
{
    private const string DefaultAppUrl = "https://sandeepsaurav92.github.io/x-clone-dotnet-react/";

    private readonly ILogger<SmtpEmailService> _logger;

    public SmtpEmailService(ILogger<SmtpEmailService> logger)
    {
        _logger = logger;
    }

    public async Task SendWelcomeEmailAsync(string name, string handle, string email)
    {
        var appUrl = GetAppUrl();
        var body =
            $"Hi {name},\n\n" +
            "Welcome to Chirp! Your account is ready.\n\n" +
            $"Username: @{handle}\n" +
            $"Email: {email}\n\n" +
            $"Log in here: {appUrl}\n\n" +
            "Your password is the one you set at sign-up.\n\n" +
            "Happy chirping,\nThe Chirp team";

        await SendAsync(email, "Welcome to Chirp", body, "welcome");
    }

    public async Task SendPasswordResetEmailAsync(string email, string resetLink)
    {
        var body =
            "Hi,\n\n" +
            "We received a request to reset your Chirp password.\n\n" +
            $"Reset your password here: {resetLink}\n\n" +
            "This link expires in 1 hour. If you did not request a reset, " +
            "you can safely ignore this email.\n\n" +
            "The Chirp team";

        await SendAsync(email, "Reset your Chirp password", body, "password reset");
    }

    private async Task SendAsync(string toEmail, string subject, string body, string kind)
    {
        var host = Environment.GetEnvironmentVariable("SMTP_HOST");
        var user = Environment.GetEnvironmentVariable("SMTP_USER");
        var password = Environment.GetEnvironmentVariable("SMTP_PASS");
        var from = Environment.GetEnvironmentVariable("SMTP_FROM") ?? user;

        if (string.IsNullOrWhiteSpace(host)
            || string.IsNullOrWhiteSpace(user)
            || string.IsNullOrWhiteSpace(password)
            || string.IsNullOrWhiteSpace(from))
        {
            if (kind == "welcome")
            {
                _logger.LogInformation(
                    "SMTP not configured; welcome email skipped for {Email}", toEmail);
            }
            else
            {
                _logger.LogInformation(
                    "SMTP not configured; password reset email skipped for {Email}", toEmail);
            }

            return;
        }

        var port = int.TryParse(Environment.GetEnvironmentVariable("SMTP_PORT"), out var parsedPort)
            ? parsedPort
            : 587;
        var enableSsl = !bool.TryParse(
            Environment.GetEnvironmentVariable("SMTP_ENABLE_SSL"), out var parsedSsl) || parsedSsl;

        try
        {
            using var client = new SmtpClient(host, port)
            {
                EnableSsl = enableSsl,
                DeliveryMethod = SmtpDeliveryMethod.Network,
                UseDefaultCredentials = false,
                Credentials = new NetworkCredential(user, password),
                Timeout = 15_000,
            };
            using var message = new MailMessage(from, toEmail, subject, body)
            {
                IsBodyHtml = false,
            };
            await client.SendMailAsync(message);
            _logger.LogInformation("Sent {Kind} email to {Email}", kind, toEmail);
        }
        catch (Exception ex)
        {
            // Email must never break sign-up or password reset.
            _logger.LogWarning(ex, "Failed to send {Kind} email to {Email}", kind, toEmail);
        }
    }

    private static string GetAppUrl()
    {
        var appUrl = Environment.GetEnvironmentVariable("APP_URL");
        return string.IsNullOrWhiteSpace(appUrl) ? DefaultAppUrl : appUrl;
    }
}
