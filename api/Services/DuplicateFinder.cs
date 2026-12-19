using System.Text.RegularExpressions;

namespace TalentMatch.Api.Services;

// Spots when a new resume is probably another version of one we already have. It only suggests:
// people share names, so the user always decides.
public static partial class DuplicateFinder
{
    public record Person(string Id, string Name, string? Email)
    {
        public static Person From(string id, string name, string resumeText) =>
            new(id, NormalizeName(name), ResumeRedactor.FirstEmail(resumeText)?.ToLowerInvariant());
    }

    // An email match is stronger evidence than a name match, so it wins. Pass the newest first.
    public static string? Find(Person added, IReadOnlyList<Person> existing) =>
        (existing.FirstOrDefault(p => added.Email is not null && p.Email == added.Email)
         ?? existing.FirstOrDefault(p => p.Name == added.Name))?.Id;

    public static string NormalizeName(string name) => Spaces().Replace(name.Trim(), " ").ToUpperInvariant();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Spaces();
}
