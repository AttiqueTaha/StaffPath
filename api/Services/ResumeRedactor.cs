using System.Text.RegularExpressions;

namespace TalentMatch.Api.Services;

// Hides the candidate's name and contact details before a resume is scored, so they can't
// influence the verdict. This reduces bias rather than removing it: schools, places and
// pronouns in the text are still visible to the model.
public static partial class ResumeRedactor
{
    public static string Redact(string text, string candidateName)
    {
        var result = EmailPattern().Replace(text, "[email]");
        result = PhonePattern().Replace(result, "[phone]");

        var words = candidateName.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(Regex.Escape).ToList();
        if (words.Count > 0)
            result = Regex.Replace(result, $@"(?<!\w){string.Join(@"\s+", words)}(?!\w)", "[candidate]", RegexOptions.IgnoreCase);

        return result;
    }

    public static string? FirstEmail(string text) => EmailPattern().Match(text) is { Success: true } m ? m.Value : null;

    [GeneratedRegex(@"[\w.+-]+@[\w-]+(\.[\w-]+)+")]
    private static partial Regex EmailPattern();

    // International (+44 ...) or 3-3-4 numbers only: a looser pattern also eats "2019 - 2023".
    [GeneratedRegex(@"(?<!\w)(\+\d[\d ().-]{7,}\d|\(?\d{3}\)?[ .-]\d{3}[ .-]\d{4})(?!\w)")]
    private static partial Regex PhonePattern();
}
