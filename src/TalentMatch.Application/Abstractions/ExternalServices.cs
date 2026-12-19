namespace TalentMatch.Application.Abstractions;

public interface IEmbeddingService
{
    Task<float[]> EmbedAsync(string text, CancellationToken ct = default);
    Task<List<float[]>> EmbedAsync(IReadOnlyList<string> texts, CancellationToken ct = default);
}

// Both methods throw if the file is damaged or password-protected.
public interface IPdfReader
{
    string ExtractText(Stream pdf);

    // One JPEG per page. Null if there are more than maxPages.
    IReadOnlyList<byte[]>? RenderPages(byte[] pdf, int maxPages);
}

// Made-up demo data.
public interface ISampleLibrary
{
    Task<SampleSet?> GetAsync(CancellationToken ct);

    // Null if there is no sample with this name.
    Stream? OpenResume(string name);
}
