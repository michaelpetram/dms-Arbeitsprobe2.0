using Microsoft.Extensions.Options;
using PDFtoImage;
using SkiaSharp;
using Tesseract;
using UglyToad.PdfPig;

namespace Ocr;

/// <summary>
/// Builds a new PDF in which every page shows the original page image with an invisible,
/// selectable and searchable text layer on top (Tesseract's own PDF renderer).
///
/// Needs pdf.ttf in the tessdata folder (it is the font used for the invisible text).
/// The result is a NEW file: pages are re-rendered as images. Keep the original PDF as well.
/// </summary>
public sealed class SearchablePdfService(IOptions<OcrOptions> options, ILogger<SearchablePdfService> logger)
{
    private readonly OcrOptions opt = options.Value;

    // CPU-bound and blocking: call it from the background worker.
    public byte[] Create(byte[] pdfBytes, string title, CancellationToken ct = default)
    {
        var tessdata = Path.IsPathRooted(opt.TessdataPath)
            ? opt.TessdataPath
            : Path.Combine(AppContext.BaseDirectory, opt.TessdataPath);

        if (!File.Exists(Path.Combine(tessdata, "pdf.ttf")))
            throw new FileNotFoundException(
                $"pdf.ttf is missing in {tessdata}. The Tesseract PDF renderer needs it for the text layer.");

        // The renderer writes <base>.pdf next to the base name you give it.
        var outputBase = Path.Combine(Path.GetTempPath(), "ocr-" + Guid.NewGuid().ToString("N"));
        var outputFile = outputBase + ".pdf";

        try
        {
            using var engine = new TesseractEngine(tessdata, opt.Languages, EngineMode.Default);
            using var doc = PdfDocument.Open(pdfBytes);
            using var renderStream = new MemoryStream(pdfBytes);

            // The file is only complete after the document scope and the renderer are disposed,
            // so both live in this block and the file is read after it.
            using (var renderer = ResultRenderer.CreatePdfRenderer(outputBase, tessdata, textonly: false))
            using (renderer.BeginDocument(string.IsNullOrWhiteSpace(title) ? "Document" : title))
            {
                for (var n = 1; n <= doc.NumberOfPages; n++)
                {
                    ct.ThrowIfCancellationRequested();

                    renderStream.Position = 0;
                    using var bitmap = Conversion.ToImage(
                        renderStream,
                        page: n - 1,
                        leaveOpen: true,
                        options: new RenderOptions { Dpi = opt.Dpi });

                    using var image = SKImage.FromBitmap(bitmap);
                    using var encoded = image.Encode(SKEncodedImageFormat.Png, 100);
                    using var pix = Pix.LoadFromMemory(encoded.ToArray());

                    // Without the resolution the page would come out at the wrong physical size.
                    pix.XRes = opt.Dpi;
                    pix.YRes = opt.Dpi;

                    using var page = engine.Process(pix);
                    renderer.AddPage(page);

                    logger.LogDebug("Searchable PDF: page {Page}/{Total} done", n, doc.NumberOfPages);
                }
            }

            return File.ReadAllBytes(outputFile);
        }
        finally
        {
            try { if (File.Exists(outputFile)) File.Delete(outputFile); }
            catch (Exception ex) { logger.LogWarning(ex, "Could not delete temp file {File}", outputFile); }
        }
    }
}
