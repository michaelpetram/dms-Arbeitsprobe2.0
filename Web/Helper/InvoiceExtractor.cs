// Setup (.NET 6+):
//   dotnet new console -n InvoiceOcr && cd InvoiceOcr
//   dotnet add package Tesseract            (charlesw/tesseract wrapper)
//   Download eng.traineddata and deu.traineddata from
//   https://github.com/tesseract-ocr/tessdata_best into a "tessdata" folder
//   and set it to "Copy to output directory" (or pass an absolute path).
//
// Input must be an image (PNG/JPG/TIFF). For PDFs, render pages to images first
// (e.g. with PDFium / Docnet.Core / PdfiumViewer) at ~300 DPI.

using System.Reflection.PortableExecutable;
using System.Text.RegularExpressions;
using Tesseract;

public record InvoiceInfo(string? InvoiceNumber, string? Company, List<LineItem> Items);

public static class InvoiceExtractor
{
    // Label (Invoice / Inv / Rechnung ...) followed by an optional "No./Nr./Number/#" and then the value.
    private static readonly Regex InvoiceNoRegex = new(
        @"(?:invoice|inv\.?|rechnung(?:s)?)[\s\-]*(?:no\.?|nr\.?|number|num\.?|#)?[\s:#\-]*([A-Z0-9][A-Z0-9\-/]{2,24})",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    public static readonly Regex LegalSuffixRegex = new(
        @"\b(GmbH|AG|UG|KG|OHG|e\.?K\.?|Ltd\.?|LLC|Inc\.?|Corp\.?|B\.?V\.?|S\.?A\.?|S\.?r\.?l\.?|Co\.)\b",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    public static InvoiceInfo Extract(string imagePath, string tessdataPath = "./tessdata", string langs = "eng+deu")
        => ExtractFromBytes(File.ReadAllBytes(imagePath), tessdataPath, langs);

    // Image bytes only (PNG/JPG/TIFF/BMP). PDF bytes are NOT supported by Leptonica.
    public static InvoiceInfo ExtractFromBytes(byte[] imageBytes, string tessdataPath = "./tessdata", string langs = "eng+deu")
    {
        using var engine = new TesseractEngine(tessdataPath, langs, EngineMode.Default);
        using var img = Pix.LoadFromMemory(imageBytes);
        using var page = engine.Process(img);

        string fullText = page.GetText();
        int pageHeight = img.Height;

        return new InvoiceInfo(
            FindInvoiceNumber(fullText),
            FindCompany(page, pageHeight),
            InvoiceLineItemParser.FromTesseract(page));
    }

    public static string? FindInvoiceNumber(string text)
    {
        foreach (Match m in InvoiceNoRegex.Matches(text))
        {
            string candidate = m.Groups[1].Value;

            // Must contain a digit, otherwise we probably captured a word like "Date".
            if (!candidate.Any(char.IsDigit)) continue;

            return candidate.Trim('-', '/');
        }
        return null;
    }

    private static string? FindCompany(Page page, int pageHeight)
    {
        var lines = new List<(string Text, int Top, int Height)>();

        using var iter = page.GetIterator();
        iter.Begin();
        do
        {
            if (!iter.TryGetBoundingBox(PageIteratorLevel.TextLine, out var box)) continue;
            string text = iter.GetText(PageIteratorLevel.TextLine)?.Trim() ?? "";
            if (text.Length < 3) continue;
            lines.Add((text, box.Y1, box.Height));
        } while (iter.Next(PageIteratorLevel.TextLine));

        // 1) Header: top 20% of the page, line with a legal suffix.
        var header = lines.Where(l => l.Top < pageHeight * 0.20).ToList();
        //var withSuffix = header.FirstOrDefault(l => LegalSuffixRegex.IsMatch(l.Text));
        var withSuffix = lines.FirstOrDefault(l => LegalSuffixRegex.IsMatch(l.Text));
        if (withSuffix.Text != null) return CleanCompany(withSuffix.Text);

        // 2) Footer: letterhead/bank-detail area often repeats the issuer with a legal suffix.
        var footer = lines.Where(l => l.Top > pageHeight * 0.80)
                          .FirstOrDefault(l => LegalSuffixRegex.IsMatch(l.Text));
        if (footer.Text != null) return CleanCompany(footer.Text);

        // 3) Fallback: tallest text (largest font) in the header, usually the logo/company name.
        if (header.Count > 0)
            return CleanCompany(header.OrderByDescending(l => l.Height).First().Text);

        return null;
    }

    // Keep the part of the line up to and including the legal suffix (drops address, phone etc. on the same line).
    public static string CleanCompany(string line)
    {
        var m = LegalSuffixRegex.Match(line);
        return m.Success ? line[..(m.Index + m.Length)].Trim(' ', ',', '|', '-') : line;
    }
}

//public static class Program
//{
//    public static void Main(string[] args)
//    {
//        string path = args.Length > 0 ? args[0] : "invoice.png";
//        var result = InvoiceExtractor.Extract(path);

//        Console.WriteLine($"Company:        {result.Company ?? "(not found)"}");
//        Console.WriteLine($"Invoice number: {result.InvoiceNumber ?? "(not found)"}");
//    }
//}
