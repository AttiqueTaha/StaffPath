using System.Net.Mail;

namespace TalentMatch.Application.Accounts;

public static class Accounts
{
    private const int MinPasswordLength = 10;

    public static string NewId() => Guid.NewGuid().ToString("N");

    public static User NewUser(string name, string email, IEnumerable<Role> roles, string passwordHash, bool mustChangePassword, DateTime now) =>
        new(NewId(), CheckName(name), CheckEmail(email), CheckRoles(roles), true, mustChangePassword, passwordHash, NewId(), now);

    public static string CheckName(string name) =>
        name.Trim() is { Length: > 0 and <= 100 } n ? n : throw new RejectedException("Enter a name of up to 100 characters.");

    // Length matters more than symbols, so there are no rules about character types.
    public static string CheckPassword(string password) =>
        password.Length is >= MinPasswordLength and <= 200
            ? password
            : throw new RejectedException($"Use a password of at least {MinPasswordLength} characters.");

    public static IReadOnlyList<Role> CheckRoles(IEnumerable<Role>? roles) =>
        roles?.Distinct().Order().ToList() is { Count: > 0 } r ? r : throw new RejectedException("Choose at least one role.");

    private static string CheckEmail(string email) =>
        MailAddress.TryCreate(email.Trim(), out var a) && a.Address == email.Trim() && a.Address.Length <= 200
            ? a.Address
            : throw new RejectedException("Enter a valid email address.");
}
