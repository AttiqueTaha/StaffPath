using System.Text;
using PDFtoImage;
using SkiaSharp;
using UglyToad.PdfPig;
using UglyToad.PdfPig.DocumentLayoutAnalysis.TextExtractor;

namespace TalentMatch.Infrastructure.Files;

public class PdfReader : IPdfReader
{
    // Sharp enough for 9pt text, and a fixed width keeps oversized pages from using huge bitmaps.
    private static readonly RenderOptions Options = new(Width: 1400, WithAspectRatio: true);

    public string ExtractText(Stream pdf)
    {
        using var document = PdfDocument.Open(pdf);
        var text = new StringBuilder();

        // page.Text runs every glyph together with no line breaks, so nobody could tell which date
        // belongs to which job. ContentOrderTextExtractor analyses the layout and keeps the lines.
        foreach (var page in document.GetPages())
            text.AppendLine(ContentOrderTextExtractor.GetText(page, true));

        return text.ToString();
    }

#pragma warning disable CA1416 // Runs on Windows, Linux and macOS, the only places this app is hosted.
    public IReadOnlyList<byte[]>? RenderPages(byte[] pdf, int maxPages) =>
        Conversion.GetPageCount(pdf) > maxPages ? null : Conversion.ToImages(pdf, options: Options).Select(ToJpeg).ToList();
#pragma warning restore CA1416

    private static byte[] ToJpeg(SKBitmap page)
    {
        using (page)
        using (var data = page.Encode(SKEncodedImageFormat.Jpeg, 85))
            return data.ToArray();
    }
}
