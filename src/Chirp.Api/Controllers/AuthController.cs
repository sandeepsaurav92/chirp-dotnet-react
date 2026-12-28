using Chirp.Core;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Chirp.Api.Controllers;

[ApiController]
[Route("api/auth")]
public sealed class AuthController : ApiControllerBase
{
    private readonly IAuthService _authService;
    private readonly JwtTokenService _jwtTokenService;
    private readonly GoogleTokenVerifier _googleTokenVerifier;
    private readonly IEmailService _emailService;

    public AuthController(
        IAuthService authService,
        JwtTokenService jwtTokenService,
        GoogleTokenVerifier googleTokenVerifier,
        IEmailService emailService)
    {
        _authService = authService;
        _jwtTokenService = jwtTokenService;
        _googleTokenVerifier = googleTokenVerifier;
        _emailService = emailService;
    }

    /// <summary>Logs in with email and password. Demo account: demo@xclone.io / demo1234.</summary>
    [AllowAnonymous]
    [HttpPost("login")]
    public IActionResult Login([FromBody] LoginRequest? request)
    {
        var user = _authService.ValidateCredentials(request?.Email, request?.Password);
        if (user is null)
        {
            return Unauthorized(new { message = "Invalid email or password." });
        }

        return Ok(new
        {
            token = _jwtTokenService.CreateToken(user),
            user = DtoMapper.ToLoginUser(user),
        });
    }

    /// <summary>
    /// Registers a new account and logs the user in immediately.
    /// A welcome email is sent fire-and-forget; sign-up never fails because of email.
    /// </summary>
    [AllowAnonymous]
    [HttpPost("register")]
    public IActionResult Register([FromBody] RegisterRequest? request)
    {
        var user = _authService.Register(request?.Name, request?.Handle, request?.Email, request?.Password);

        // Fire-and-forget: SmtpEmailService catches its own errors and no-ops
        // with a log line when SMTP is not configured.
        _ = _emailService.SendWelcomeEmailAsync(user.Name, user.Handle, user.Email);

        return Ok(new
        {
            token = _jwtTokenService.CreateToken(user),
            user = DtoMapper.ToLoginUser(user),
        });
    }

    /// <summary>
    /// Requests a password reset email. Always returns the same response so
    /// callers cannot tell whether an email address is registered.
    /// </summary>
    [AllowAnonymous]
    [HttpPost("forgot")]
    public IActionResult ForgotPassword([FromBody] ForgotPasswordRequest? request)
    {
        var token = _authService.CreatePasswordResetToken(request?.Email);
        if (token is not null && !string.IsNullOrWhiteSpace(request?.Email))
        {
            var appUrl = Environment.GetEnvironmentVariable("APP_URL")
                ?? "https://sandeepsaurav92.github.io/x-clone-dotnet-react/";
            var resetLink = appUrl.TrimEnd('/')
                + "/?resetToken=" + Uri.EscapeDataString(token)
                + "&email=" + Uri.EscapeDataString(request!.Email!.Trim());

            // Fire-and-forget; the token is never returned in the API response.
            _ = _emailService.SendPasswordResetEmailAsync(request!.Email!.Trim(), resetLink);
        }

        return Ok(new
        {
            message = "If an account exists for that email, a reset link has been sent.",
        });
    }

    /// <summary>Resets a password using the token from the reset email link.</summary>
    [AllowAnonymous]
    [HttpPost("reset")]
    public IActionResult ResetPassword([FromBody] ResetPasswordRequest? request)
    {
        _authService.ResetPassword(request?.Email, request?.Token, request?.NewPassword);
        return Ok(new { message = "Password has been reset. You can now log in." });
    }

    /// <summary>
    /// Logs in with a Google ID token obtained by the frontend from Google Identity Services.
    /// The token is verified server-side against Google's tokeninfo endpoint.
    /// </summary>
    [AllowAnonymous]
    [HttpPost("google")]
    public async Task<IActionResult> GoogleLogin(
        [FromBody] GoogleLoginRequest? request,
        CancellationToken cancellationToken)
    {
        var clientId = Environment.GetEnvironmentVariable("GOOGLE_CLIENT_ID");
        if (string.IsNullOrWhiteSpace(clientId))
        {
            return StatusCode(StatusCodes.Status501NotImplemented, new
            {
                message = "Google login is not configured on the server. " +
                          "Set the GOOGLE_CLIENT_ID environment variable to enable it.",
            });
        }

        if (string.IsNullOrWhiteSpace(request?.IdToken))
        {
            return BadRequest(new { message = "idToken is required." });
        }

        var profile = await _googleTokenVerifier.VerifyAsync(request!.IdToken!, clientId, cancellationToken);
        if (profile is null)
        {
            return Unauthorized(new { message = "Invalid Google token." });
        }

        var user = _authService.GetOrCreateGoogleUser(profile.Name, profile.Email, profile.Picture);
        return Ok(new
        {
            token = _jwtTokenService.CreateToken(user),
            user = DtoMapper.ToLoginUser(user),
        });
    }
}
