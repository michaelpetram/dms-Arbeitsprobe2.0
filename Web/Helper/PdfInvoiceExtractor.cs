// Setup:
//   dotnet add package PdfPig
//
// Works for PDFs that already contain a text layer (not scans).
// Reuses the regexes/helpers from InvoiceExtractor.cs.

using System.Text;
using UglyToad.PdfPig;
using UglyToad.PdfPig.Content;
using UglyToad.PdfPig.DocumentLayoutAnalysis.TextExtractor;

public static class PdfInvoiceExtractor
{
    // Below this many characters we assume the PDF is a scan and fall back to OCR.
    private const int MinCharsForTextLayer = 30;

    public static InvoiceInfo? Extract(string pdfPath) => Extract(File.ReadAllBytes(pdfPath));

    public static InvoiceInfo? Extract(byte[] pdfBytes)
    {
        using var doc = PdfDocument.Open(pdfBytes);
        var page = doc.GetPage(1); // invoice number + issuer are almost always on page 1

        string text = ContentOrderTextExtractor.GetText(page);

        // No usable text layer -> scanned PDF. Render the page to an image and use the Tesseract extractor.
        if (text.Trim().Length < MinCharsForTextLayer)
            return null;

        return new InvoiceInfo(
            InvoiceExtractor.FindInvoiceNumber(text),
            FindCompany(page),
            InvoiceLineItemParser.FromPdf(pdfBytes));
    }

    // Full text of all pages, if you just need the raw text.
    public static string GetAllText(string pdfPath)
    {
        using var doc = PdfDocument.Open(pdfPath);
        var sb = new StringBuilder();
        foreach (var page in doc.GetPages())
            sb.AppendLine(ContentOrderTextExtractor.GetText(page));
        return sb.ToString();
    }

    private static string? FindCompany(Page page)
    {
        // Group words into lines by their baseline (PDF origin is bottom-left, so higher Y = higher on page).
        var lines = page.GetWords()
            .GroupBy(w => Math.Round(w.BoundingBox.Bottom / 3))
            .Select(g =>
            {
                var words = g.OrderBy(w => w.BoundingBox.Left).ToList();
                return new
                {
                    Text = string.Join(" ", words.Select(w => w.Text)),
                    Y = words.Max(w => w.BoundingBox.Top),
                    FontSize = words.Max(w => w.Letters.Count > 0 ? w.Letters[0].PointSize : 0)
                };
            })
            .Where(l => l.Text.Length >= 3)
            .OrderByDescending(l => l.Y)
            .ToList();

        double h = page.Height;
        var header = lines.Where(l => l.Y > h * 0.80).ToList();
        var footer = lines.Where(l => l.Y < h * 0.20).ToList();

        // 1) Header line with a legal suffix.
        var hit = header.FirstOrDefault(l => InvoiceExtractor.LegalSuffixRegex.IsMatch(l.Text));
        if (hit != null) return InvoiceExtractor.CleanCompany(hit.Text);

        // 2) Footer line with a legal suffix.
        hit = footer.FirstOrDefault(l => InvoiceExtractor.LegalSuffixRegex.IsMatch(l.Text));
        if (hit != null) return InvoiceExtractor.CleanCompany(hit.Text);

        // 3) Largest font in the header.
        return header.OrderByDescending(l => l.FontSize).FirstOrDefault()?.Text;
    }
}

// Usage with automatic OCR fallback:
//
// var info = PdfInvoiceExtractor.Extract("invoice.pdf");
// if (info == null)
// {
//     // scanned PDF: render page 1 to PNG (e.g. Docnet.Core / PDFium), then:
//     info = InvoiceExtractor.Extract("page1.png");
// }
// Console.WriteLine($"{info.Company} / {info.InvoiceNumber}");
