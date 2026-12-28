namespace Chirp.Core;

/// <summary>
/// Sends transactional email. Implementations must never throw into the
/// request path: sign-up and password reset succeed even when email fails.
/// </summary>
public interface IEmailService
{
    Task SendWelcomeEmailAsync(string name, string handle, string email);
    Task SendPasswordResetEmailAsync(string email, string resetLink);
}
