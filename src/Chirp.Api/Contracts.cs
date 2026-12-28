namespace Chirp.Api;

/// <summary>Request body for POST /api/auth/login.</summary>
public sealed record LoginRequest(string? Email, string? Password);

/// <summary>Request body for POST /api/auth/register.</summary>
public sealed record RegisterRequest(string? Name, string? Handle, string? Email, string? Password);

/// <summary>Request body for POST /api/auth/forgot.</summary>
public sealed record ForgotPasswordRequest(string? Email);

/// <summary>Request body for POST /api/auth/reset.</summary>
public sealed record ResetPasswordRequest(string? Email, string? Token, string? NewPassword);

/// <summary>Request body for POST /api/auth/google (Google ID token from the frontend).</summary>
public sealed record GoogleLoginRequest(string? IdToken);

/// <summary>Request body for POST /api/posts and POST /api/posts/{id}/reply.</summary>
public sealed record CreatePostRequest(string? Text);
