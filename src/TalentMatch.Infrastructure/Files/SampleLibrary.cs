namespace TalentMatch.Infrastructure.Files;

public class SampleLibrary(string folder) : ISampleLibrary
{
    private readonly string _resumes = Path.Combine(folder, "resumes");

    public async Task<SampleSet?> GetAsync(CancellationToken ct)
    {
        var jobFile = Path.Combine(folder, "job-description.txt");
        if (!File.Exists(jobFile)) return null;

        // First line is the title, the rest is the description.
        var parts = (await File.ReadAllTextAsync(jobFile, ct)).Split('\n', 2);
        return new SampleSet(parts[0].Trim(), parts.ElementAtOrDefault(1)?.Trim() ?? "", ResumeNames());
    }

    // Matching against the listing, not building a path from input, rules out path tricks.
    public Stream? OpenResume(string name) =>
        ResumeNames().Contains(name) ? File.OpenRead(Path.Combine(_resumes, name)) : null;

    private List<string> ResumeNames() => Directory.Exists(_resumes)
        ? Directory.GetFiles(_resumes, "*.pdf").Select(p => Path.GetFileName(p)!).Order().ToList()
        : [];
}
