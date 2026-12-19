using Microsoft.AspNetCore.Identity;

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
