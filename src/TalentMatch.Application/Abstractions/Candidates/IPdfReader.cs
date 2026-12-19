namespace TalentMatch.Application.Abstractions;

// Both methods throw if the file is damaged or password-protected.
public interface IPdfReader
{
    string ExtractText(Stream pdf);

    // One JPEG per page. Null if there are more than maxPages.
    IReadOnlyList<byte[]>? RenderPages(byte[] pdf, int maxPages);
}
