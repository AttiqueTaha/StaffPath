namespace TalentMatch.Application.Abstractions;

public interface IEmbeddingService
{
    Task<float[]> EmbedAsync(string text, CancellationToken ct = default);
    Task<List<float[]>> EmbedAsync(IReadOnlyList<string> texts, CancellationToken ct = default);
}
