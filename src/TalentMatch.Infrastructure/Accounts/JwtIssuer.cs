using System.Security.Claims;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace TalentMatch.Infrastructure.Accounts;

public class JwtIssuer(JwtSettings settings, TimeProvider time) : IAccessTokenIssuer
{
    public (string Token, DateTime ExpiresAt) Issue(User user)
    {
        var now = time.GetUtcNow().UtcDateTime;
        List<Claim> claims =
        [
            new(JwtRegisteredClaimNames.Sub, user.Id),
            .. user.Roles.Select(r => new Claim("role", r.ToString())),
            new(JwtSettings.SessionVersionClaim, user.SessionVersion),
        ];
        if (user.MustChangePassword) claims.Add(new(JwtSettings.MustChangePasswordClaim, "true"));

        var token = new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Subject = new ClaimsIdentity(claims),
            Issuer = JwtSettings.Issuer,
            Audience = JwtSettings.Issuer,
            IssuedAt = now,
            NotBefore = now,
            Expires = now + JwtSettings.Lifetime,
            SigningCredentials = new SigningCredentials(settings.Key, SecurityAlgorithms.HmacSha256),
        });
        return (token, now + JwtSettings.Lifetime);
    }
}
