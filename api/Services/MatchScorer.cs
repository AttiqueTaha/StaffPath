using System.Text;
using TalentMatch.Api.Models;

namespace TalentMatch.Api.Services;

// The part of ranking that involves no AI. The model judges one requirement at a time; this
// class checks the model's quotes and turns the verdicts into a score. Same verdicts in, same
// score out, and every point can be traced to a requirement.
public static class MatchScorer
{
    public const int MustWeight = 3;
    public const int NiceWeight = 1;

    public static int Score(IReadOnlyList<Requirement> requirements, IReadOnlyList<Verdict> verdicts)
    {
        double earned = 0, possible = 0;
        foreach (var requirement in requirements)
        {
            var weight = requirement.Priority == Priority.Must ? MustWeight : NiceWeight;
            possible += weight;
            earned += weight * StatusOf(requirement, verdicts) switch
            {
                MatchStatus.Met => 1.0,
                MatchStatus.Partial => 0.5,
                _ => 0.0,
            };
        }

        return possible == 0 ? 0 : (int)Math.Round(100 * earned / possible, MidpointRounding.AwayFromZero);
    }

    public static MatchStatus StatusOf(Requirement requirement, IReadOnlyList<Verdict> verdicts) =>
        verdicts.FirstOrDefault(v => v.RequirementId == requirement.Id)?.Status ?? MatchStatus.Missing;

    // Keeps only quotes that really are in the resume. A claim left with none loses one level:
    // met becomes partial, partial becomes missing. Models do invent quotes, and this keeps an
    // invented one from winning a rank.
    public static Verdict Verify(
        string requirementId, MatchStatus status, IReadOnlyList<string> quotes, string note, string resumeText)
    {
        if (status == MatchStatus.Missing) return new Verdict(requirementId, status, [], note, false);

        var real = quotes.Where(q => ContainsQuote(resumeText, q)).Select(q => q.Trim()).Distinct().ToList();
        if (real.Count > 0) return new Verdict(requirementId, status, real, note, true);

        var lowered = status == MatchStatus.Met ? MatchStatus.Partial : MatchStatus.Missing;
        return new Verdict(requirementId, lowered, [], note, false);
    }

    // Compares letters, digits, + and # only. PDF extraction changes spacing, line breaks and
    // punctuation, none of which make a quote false.
    public static bool ContainsQuote(string text, string quote)
    {
        var needle = Normalize(quote);
        return needle.Length >= 2 && Normalize(text).Contains(needle);
    }

    private static string Normalize(string s)
    {
        var sb = new StringBuilder(s.Length);
        foreach (var c in s)
            if (char.IsLetterOrDigit(c) || c is '+' or '#') sb.Append(char.ToLowerInvariant(c));
        return sb.ToString();
    }
}
