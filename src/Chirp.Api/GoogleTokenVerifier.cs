using System.Globalization;
using System.Text.Json;

namespace Chirp.Api;

/// <summary>Profile data extracted from a verified Google ID token.</summary>
public sealed record GoogleProfile(string Name, string Email, string? Picture);

/// <summary>
/// Verifies Google ID tokens server-side using Google's tokeninfo endpoint.
/// Checks the audience (our OAuth client id), the issuer, and the expiry,
/// as recommended for the tokeninfo flow. Returns null for any invalid token.
/// </summary>
public sealed class GoogleTokenVerifier
{
    private readonly HttpClient _httpClient;

    public GoogleTokenVerifier(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    public async Task<GoogleProfile?> VerifyAsync(
        string idToken,
        string expectedClientId,
        CancellationToken cancellationToken)
    {
        var url = "https://oauth2.googleapis.com/tokeninfo?id_token=" +
                  Uri.EscapeDataString(idToken);

        JsonDocument document;
        try
        {
            using var response = await _httpClient.GetAsync(url, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                return null;
            }

            var json = await response.Content.ReadAsStringAsync(cancellationToken);
            document = JsonDocument.Parse(json);
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException or TaskCanceledException)
        {
            return null;
        }

        using (document)
        {
            var root = document.RootElement;

            var audience = GetString(root, "aud");
            if (!string.Equals(audience, expectedClientId, StringComparison.Ordinal))
            {
                return null;
            }

            var issuer = GetString(root, "iss");
            if (issuer is not ("accounts.google.com" or "https://accounts.google.com"))
            {
                return null;
            }

            var expires = GetString(root, "exp");
            if (!long.TryParse(expires, NumberStyles.Integer, CultureInfo.InvariantCulture, out var expUnix)
                || DateTimeOffset.FromUnixTimeSeconds(expUnix) <= DateTimeOffset.UtcNow)
            {
                return null;
            }

            var emailVerified = GetString(root, "email_verified");
            if (emailVerified is not null
                && !string.Equals(emailVerified, "true", StringComparison.OrdinalIgnoreCase))
            {
                return null;
            }

            var email = GetString(root, "email");
            if (string.IsNullOrWhiteSpace(email))
            {
                return null;
            }

            var name = GetString(root, "name");
            if (string.IsNullOrWhiteSpace(name))
            {
                name = email.Split('@')[0];
            }

            return new GoogleProfile(name, email, GetString(root, "picture"));
        }
    }

    private static string? GetString(JsonElement root, string propertyName)
    {
        if (!root.TryGetProperty(propertyName, out var value))
        {
            return null;
        }

        return value.ValueKind switch
        {
            JsonValueKind.String => value.GetString(),
            JsonValueKind.Number => value.GetRawText(),
            JsonValueKind.True => "true",
            JsonValueKind.False => "false",
            _ => null,
        };
    }
}
