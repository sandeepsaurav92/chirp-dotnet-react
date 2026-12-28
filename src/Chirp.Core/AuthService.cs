using System.Net.Mail;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace Chirp.Core;

public interface IAuthService
{
    /// <summary>Returns the user when the credentials match, otherwise null.</summary>
    UserEntity? ValidateCredentials(string? email, string? password);

    /// <summary>
    /// Registers a new account with a PBKDF2-hashed password.
    /// Throws <see cref="ChirpValidationException"/> on invalid input and
    /// <see cref="ChirpConflictException"/> on duplicate email or handle.
    /// </summary>
    UserEntity Register(string? name, string? handle, string? email, string? password);

    /// <summary>
    /// Finds the account for a verified Google profile, creating it on first sign-in.
    /// The handle is derived from the email prefix and made unique.
    /// </summary>
    UserEntity GetOrCreateGoogleUser(string name, string email, string? pictureUrl);

    /// <summary>
    /// Creates a password reset token for the account with this email and returns the
    /// raw token (only its SHA-256 hash is stored, expiring after 1 hour).
    /// Returns null when no account exists, so callers can respond without
    /// revealing whether the email is registered.
    /// </summary>
    string? CreatePasswordResetToken(string? email);

    /// <summary>
    /// Validates a reset token and sets a new PBKDF2-hashed password.
    /// The token is invalidated after use. Throws
    /// <see cref="ChirpValidationException"/> on any invalid input.
    /// </summary>
    void ResetPassword(string? email, string? token, string? newPassword);
}

public sealed partial class AuthService : IAuthService
{
    private static readonly string[] AvatarPalette =
    {
        "#1d9bf0", "#e0245e", "#17bf63", "#794bc4",
        "#f45d22", "#ffad1f", "#00b8a9", "#e1306c",
    };

    private sealed record ResetTokenRecord(string UserId, string TokenHash, DateTimeOffset ExpiresAt);

    private readonly IChirpStore _store;
    private readonly Func<DateTimeOffset> _clock;
    private readonly List<ResetTokenRecord> _resetTokens = new();

    public AuthService(IChirpStore store, Func<DateTimeOffset>? clock = null)
    {
        _store = store;
        _clock = clock ?? (() => DateTimeOffset.UtcNow);
    }

    [GeneratedRegex("^[A-Za-z0-9_]{3,15}$")]
    private static partial Regex HandleRegex();

    public UserEntity? ValidateCredentials(string? email, string? password)
    {
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrEmpty(password))
        {
            return null;
        }

        lock (_store.SyncRoot)
        {
            var user = _store.FindUserByEmail(email);
            return user is not null && PasswordHasher.Verify(password, user.PasswordHash)
                ? user
                : null;
        }
    }

    public UserEntity Register(string? name, string? handle, string? email, string? password)
    {
        var trimmedName = name?.Trim() ?? string.Empty;
        if (trimmedName.Length == 0)
        {
            throw new ChirpValidationException("Name is required.");
        }

        var trimmedHandle = handle?.Trim().TrimStart('@') ?? string.Empty;
        if (!HandleRegex().IsMatch(trimmedHandle))
        {
            throw new ChirpValidationException(
                "Handle must be 3-15 characters and contain only letters, numbers, and underscores.");
        }

        var trimmedEmail = email?.Trim() ?? string.Empty;
        if (!IsValidEmail(trimmedEmail))
        {
            throw new ChirpValidationException("A valid email address is required.");
        }

        if (password is null || password.Length < 6)
        {
            throw new ChirpValidationException("Password must be at least 6 characters.");
        }

        lock (_store.SyncRoot)
        {
            if (_store.FindUserByEmail(trimmedEmail) is not null)
            {
                throw new ChirpConflictException("Email already registered");
            }

            if (_store.FindUserByHandle(trimmedHandle) is not null)
            {
                throw new ChirpConflictException("Username already taken");
            }

            var user = new UserEntity
            {
                Id = Guid.NewGuid().ToString("N"),
                Name = trimmedName,
                Handle = trimmedHandle,
                Email = trimmedEmail,
                PasswordHash = PasswordHasher.Hash(password),
                AvatarColor = PickAvatarColor(trimmedEmail),
                AvatarUrl = null,
                Bio = string.Empty,
                Verified = false,
                JoinedAt = DateTimeOffset.UtcNow,
                Followers = 0,
                Following = 0,
            };
            _store.AddUser(user);
            _store.SaveChanges();
            return user;
        }
    }

    public UserEntity GetOrCreateGoogleUser(string name, string email, string? pictureUrl)
    {
        lock (_store.SyncRoot)
        {
            var existing = _store.FindUserByEmail(email);
            if (existing is not null)
            {
                if (!string.IsNullOrWhiteSpace(pictureUrl))
                {
                    existing.AvatarUrl = pictureUrl;
                    _store.SaveChanges();
                }

                return existing;
            }

            var handle = HandleGenerator.DeriveHandle(
                email, _store.Users.Select(u => u.Handle));
            var user = new UserEntity
            {
                Id = Guid.NewGuid().ToString("N"),
                Name = string.IsNullOrWhiteSpace(name) ? handle : name.Trim(),
                Handle = handle,
                Email = email.Trim(),
                PasswordHash = string.Empty,
                AvatarColor = PickAvatarColor(email),
                AvatarUrl = pictureUrl,
                Bio = string.Empty,
                Verified = false,
                JoinedAt = DateTimeOffset.UtcNow,
                Followers = 0,
                Following = 0,
            };
            _store.AddUser(user);
            _store.SaveChanges();
            return user;
        }
    }

    public string? CreatePasswordResetToken(string? email)
    {
        if (string.IsNullOrWhiteSpace(email))
        {
            return null;
        }

        lock (_store.SyncRoot)
        {
            var user = _store.FindUserByEmail(email);
            if (user is null)
            {
                return null;
            }

            // A new request invalidates any earlier tokens for this user.
            _resetTokens.RemoveAll(t => t.UserId == user.Id);

            var rawToken = Base64UrlEncode(RandomNumberGenerator.GetBytes(32));
            _resetTokens.Add(new ResetTokenRecord(
                user.Id,
                HashToken(rawToken),
                _clock().AddHours(1)));
            return rawToken;
        }
    }

    public void ResetPassword(string? email, string? token, string? newPassword)
    {
        if (newPassword is null || newPassword.Length < 6)
        {
            throw new ChirpValidationException("Password must be at least 6 characters.");
        }

        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(token))
        {
            throw new ChirpValidationException("Invalid or expired reset token.");
        }

        lock (_store.SyncRoot)
        {
            var user = _store.FindUserByEmail(email);
            var tokenHash = HashToken(token.Trim());
            var record = user is null
                ? null
                : _resetTokens.FirstOrDefault(t =>
                    t.UserId == user.Id
                    && CryptographicOperations.FixedTimeEquals(
                        Encoding.UTF8.GetBytes(t.TokenHash),
                        Encoding.UTF8.GetBytes(tokenHash)));

            if (user is null || record is null || record.ExpiresAt <= _clock())
            {
                throw new ChirpValidationException("Invalid or expired reset token.");
            }

            user.PasswordHash = PasswordHasher.Hash(newPassword);
            _resetTokens.RemoveAll(t => t.UserId == user.Id);
            _store.SaveChanges();
        }
    }

    private static string HashToken(string rawToken) =>
        Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(rawToken)));

    private static string Base64UrlEncode(byte[] bytes) =>
        Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    private static bool IsValidEmail(string email)
    {
        if (email.Length == 0 || email.Contains(' '))
        {
            return false;
        }

        try
        {
            var address = new MailAddress(email);
            return string.Equals(address.Address, email, StringComparison.OrdinalIgnoreCase)
                && address.Host.Contains('.');
        }
        catch (FormatException)
        {
            return false;
        }
    }

    private static string PickAvatarColor(string seed)
    {
        var hash = 0;
        foreach (var c in seed.ToLowerInvariant())
        {
            hash = (hash * 31 + c) & int.MaxValue;
        }

        return AvatarPalette[hash % AvatarPalette.Length];
    }
}
