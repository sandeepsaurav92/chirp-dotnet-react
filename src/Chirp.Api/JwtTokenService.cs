using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Chirp.Core;
using Microsoft.IdentityModel.Tokens;

namespace Chirp.Api;

/// <summary>Issues signed JWT access tokens for authenticated users.</summary>
public sealed class JwtTokenService
{
    public const string Issuer = "Chirp";
    public const string Audience = "Chirp";

    private readonly byte[] _signingKey;

    public JwtTokenService(byte[] signingKey)
    {
        _signingKey = signingKey;
    }

    public string CreateToken(UserEntity user)
    {
        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, user.Id),
            new(ClaimTypes.NameIdentifier, user.Id),
            new(JwtRegisteredClaimNames.Email, user.Email),
            new(ClaimTypes.Name, user.Name),
            new("handle", user.Handle),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString("N")),
        };

        var credentials = new SigningCredentials(
            new SymmetricSecurityKey(_signingKey),
            SecurityAlgorithms.HmacSha256);

        var token = new JwtSecurityToken(
            issuer: Issuer,
            audience: Audience,
            claims: claims,
            expires: DateTime.UtcNow.AddDays(7),
            signingCredentials: credentials);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}
