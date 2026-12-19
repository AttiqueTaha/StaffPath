using System.Security.Claims;
using System.Security.Cryptography;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.Tokens;

namespace TalentMatch.Infrastructure.Accounts;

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
