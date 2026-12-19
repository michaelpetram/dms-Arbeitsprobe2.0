using Microsoft.Extensions.Options;
using PDFtoImage;
using SkiaSharp;
using Tesseract;
using UglyToad.PdfPig;

namespace Ocr;

public sealed class OcrOptions
{
    /// <summary>Folder with the *.traineddata files, relative to the app folder or absolute.</summary>
    public string TessdataPath { get; set; } = "tessdata";

    /// <summary>Tesseract language codes joined with '+', e.g. "deu+eng".</summary>
    public string Languages { get; set; } = "deu+eng";

    /// <summary>Render resolution for scanned pages. 300 is the usual sweet spot.</summary>
    public int Dpi { get; set; } = 300;

    /// <summary>Pages with at least this many embedded characters are treated as digital and skip OCR.</summary>
    public int MinEmbeddedChars { get; set; } = 25;
}

public sealed record PageText(int PageNumber, string Text, float? Confidence, bool UsedOcr);

/// <summary>
/// Extracts text from a PDF page by page. Pages that already contain text are read directly;
/// only scanned pages are rendered to an image and sent through Tesseract.
/// </summary>
public sealed class PdfOcrService(IOptions<OcrOptions> options, ILogger<PdfOcrService> logger)
{
    private readonly OcrOptions opt = options.Value;

    // CPU-bound and blocking: call it from a background worker, not from a request or a component.
    public IReadOnlyList<PageText> Extract(Stream pdf, CancellationToken ct = default)
    {
        using var buffer = new MemoryStream();
        pdf.CopyTo(buffer);
        var bytes = buffer.ToArray();

        var tessdata = Path.IsPathRooted(opt.TessdataPath)
            ? opt.TessdataPath
            : Path.Combine(AppContext.BaseDirectory, opt.TessdataPath);

        var results = new List<PageText>();
        TesseractEngine? engine = null; // created on first scanned page; the engine is not thread-safe

        try
        {
            using var doc = PdfDocument.Open(bytes);
            using var renderStream = new MemoryStream(bytes);

            for (var n = 1; n <= doc.NumberOfPages; n++)
            {
                ct.ThrowIfCancellationRequested();

                var embedded = doc.GetPage(n).Text?.Trim() ?? "";
                if (embedded.Length >= opt.MinEmbeddedChars)
                {
                    results.Add(new PageText(n, embedded, null, UsedOcr: false));
                    continue;
                }

                engine ??= new TesseractEngine(tessdata, opt.Languages, EngineMode.Default);

                renderStream.Position = 0;
                using var bitmap = Conversion.ToImage(
                    renderStream,
                    page: n - 1, // zero-based
                    leaveOpen: true,
                    options: new RenderOptions { Dpi = opt.Dpi });

                using var image = SKImage.FromBitmap(bitmap);
                using var encoded = image.Encode(SKEncodedImageFormat.Png, 100);
                using var pix = Pix.LoadFromMemory(encoded.ToArray());
                using var page = engine.Process(pix);

                var text = page.GetText().Trim();
                var confidence = page.GetMeanConfidence(); // 0..1
                logger.LogDebug("OCR page {Page}: {Chars} chars, confidence {Confidence:P0}", n, text.Length, confidence);

                results.Add(new PageText(n, text, confidence, UsedOcr: true));
            }
        }
        finally
        {
            engine?.Dispose();
        }

        return results;
    }
}
