namespace TalentMatch.Application.Abstractions;

// Made-up demo data.
public interface ISampleLibrary
{
    Task<SampleSet?> GetAsync(CancellationToken ct);

    // Null if there is no sample with this name.
    Stream? OpenResume(string name);
}
