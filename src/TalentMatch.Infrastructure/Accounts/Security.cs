using System.Security.Claims;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace TalentMatch.Infrastructure.Accounts;

// ASP.NET Core Identity's PBKDF2 hasher, which salts and picks the work factor.
public class PasswordHasher : Application.Abstractions.IPasswordHasher
{
    private static readonly PasswordHasher<object> Inner = new();
    private static readonly object NoUser = new();

    public string Hash(string password) => Inner.HashPassword(NoUser, password);

    public bool Verify(string hash, string password) =>
        Inner.VerifyHashedPassword(NoUser, hash, password) != PasswordVerificationResult.Failed;
}

public class JwtSettings(byte[] key)
{
    public const string Issuer = "TalentMatch";
    public const string SessionVersionClaim = "ver";
    public const string MustChangePasswordClaim = "pwd";
    public static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(15);

    public SymmetricSecurityKey Key { get; } = new(key);

    // Uses Jwt:Key if set (base64, at least 32 bytes). Otherwise creates one on first run and keeps
    // it next to the database, so a clone works without setup and no key is ever in the code.
    public static JwtSettings Load(IConfiguration config, string keyFile)
    {
        if (config["Jwt:Key"] is { Length: > 0 } configured)
        {
            var key = Convert.FromBase64String(configured);
            return key.Length >= 32 ? new JwtSettings(key) : throw new InvalidOperationException("Jwt:Key must be at least 32 bytes.");
        }

        if (!File.Exists(keyFile))
        {
            Directory.CreateDirectory(Path.GetDirectoryName(keyFile)!);
            File.WriteAllText(keyFile, Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)));
        }

        return new JwtSettings(Convert.FromBase64String(File.ReadAllText(keyFile)));
    }
}

public class JwtIssuer(JwtSettings settings, TimeProvider time) : IAccessTokenIssuer
{
    public (string Token, DateTime ExpiresAt) Issue(User user)
    {
        var now = time.GetUtcNow().UtcDateTime;
        List<Claim> claims =
        [
            new(JwtRegisteredClaimNames.Sub, user.Id),
            new("role", user.Role.ToString()),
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
