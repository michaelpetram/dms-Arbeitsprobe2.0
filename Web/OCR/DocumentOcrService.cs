// Setup:
//   dotnet add package Tesseract
//   dotnet add package PdfPig
//   dotnet add package Docnet.Core                 (PDFium wrapper, renders PDF pages to pixels)
//   dotnet add package SixLabors.ImageSharp        (converts raw pixels to PNG for Tesseract)
//
// Why the error happened:
//   Tesseract's Pix.LoadFromMemory() / Pix.LoadFromFile() use Leptonica, which can only read images
//   (PNG, JPG, TIFF, BMP ...). Passing PDF bytes gives "Pdf reading is not supported".
//   A PDF must be (a) read via its text layer, or (b) rendered to an image first.

using Docnet.Core;
using Docnet.Core.Models;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using SixLabors.ImageSharp.Processing;

public class DocumentOcrService
{
    private const double RenderDpi = 300.0;

    // PDFium (Docnet) is not thread-safe, so only one render at a time.
    private static readonly object PdfiumLock = new();

    private readonly string _tessdataPath;

    public DocumentOcrService(string tessdataPath = "./tessdata")
    {
        _tessdataPath = tessdataPath;
    }

    /// <summary>Call this from your upload handler with the raw file bytes.</summary>
    public InvoiceInfo Extract(byte[] fileBytes)
    {
        if (IsPdf(fileBytes))
        {
            // 1) Digital PDF with a text layer: exact text, no OCR needed.
            var fromTextLayer = PdfInvoiceExtractor.Extract(fileBytes);
            if (fromTextLayer != null)
                return fromTextLayer;

            // 2) Scanned PDF: render page 1 to PNG, then OCR it.
            byte[] png = RenderFirstPageToPng(fileBytes);
            return InvoiceExtractor.ExtractFromBytes(png, _tessdataPath);
        }

        // Plain image upload (PNG/JPG/TIFF)
        return InvoiceExtractor.ExtractFromBytes(fileBytes, _tessdataPath);
    }

    // PDF files start with "%PDF". Checking the header is safer than trusting the file extension.
    private static bool IsPdf(byte[] bytes) =>
        bytes.Length > 4 && bytes[0] == 0x25 && bytes[1] == 0x50 && bytes[2] == 0x44 && bytes[3] == 0x46;

    private static byte[] RenderFirstPageToPng(byte[] pdfBytes)
    {
        byte[] raw;
        int width, height;

        lock (PdfiumLock)
        {
            // PDF pages are 72 units per inch, so 300/72 gives a 300 DPI render.
            using var docReader = DocLib.Instance.GetDocReader(pdfBytes, new PageDimensions(RenderDpi / 72.0));
            using var pageReader = docReader.GetPageReader(0);

            raw = pageReader.GetImage();          // BGRA bytes
            width = pageReader.GetPageWidth();
            height = pageReader.GetPageHeight();
        }

        using var image = Image.LoadPixelData<Bgra32>(raw, width, height);

        // PDFium output has a transparent background; flatten onto white,
        // otherwise Tesseract sees black text on a black background.
        image.Mutate(x => x.BackgroundColor(Color.White));

        using var ms = new MemoryStream();
        image.SaveAsPng(ms);
        return ms.ToArray();
    }
}

// Usage in a Blazor upload handler (IBrowserFile):
//
// using var ms = new MemoryStream();
// await file.OpenReadStream(maxAllowedSize: 20 * 1024 * 1024).CopyToAsync(ms);
// var info = ocrService.Extract(ms.ToArray());
// Logger.LogInformation("{Company} / {InvoiceNo}", info.Company, info.InvoiceNumber);
//
// Register once in Program.cs:
// builder.Services.AddSingleton(new DocumentOcrService(Path.Combine(AppContext.BaseDirectory, "tessdata")));
