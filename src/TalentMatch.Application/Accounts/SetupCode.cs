using System.Security.Cryptography;

namespace TalentMatch.Application.Accounts;

// Proves that whoever creates the first admin can see the API's window, so a stranger who finds a new
// installation first can't claim it. Kept in memory only: every start makes a new one.
public class SetupCode
{
    // No letters or digits that look alike.
    private const string Alphabet = "ABCDEFGHJKMNPQRSTUVWXYZ23456789";

    private readonly string _code = RandomNumberGenerator.GetString(Alphabet, 8);

    public string Value => $"{_code[..4]}-{_code[4..]}";

    // Forgives case, spaces and the dash.
    public bool Matches(string? typed) =>
        typed is not null && new string(typed.Where(char.IsLetterOrDigit).ToArray()).Equals(_code, StringComparison.OrdinalIgnoreCase);
}
