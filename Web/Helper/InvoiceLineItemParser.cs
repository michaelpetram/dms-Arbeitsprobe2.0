// Extracts invoice line items ("Positionen") using word coordinates.
//
// Idea:
//   1. Group words into text lines by Y position.
//   2. Find the table header line (Pos / Beschreibung / Menge / Einzelpreis / Gesamt ...).
//   3. Turn each header cell into a column (its X range).
//   4. Walk the lines below the header, put every word into the column it sits under.
//   5. Stop at the totals block (Summe / Netto / MwSt / Gesamtbetrag ...).
//   6. Lines without a quantity/price/total are continuation lines of the previous description.
//
// The parser only needs words with coordinates (Y growing downwards), so the same code works for
// digital PDFs (PdfPig) and scans (Tesseract). Adapters for both are at the bottom.
//
// Setup: same packages as before (PdfPig, Tesseract).

using System.Globalization;
using System.Text.RegularExpressions;
using Tesseract;
using UglyToad.PdfPig;

public record PosWord(string Text, double Left, double Right, double Top, double Bottom)
{
    public double CenterX => (Left + Right) / 2;
    public double CenterY => (Top + Bottom) / 2;
    public double Height => Bottom - Top;
}

public class LineItem
{
    public string? Pos { get; set; }
    public string Description { get; set; } = "";
    public decimal? Quantity { get; set; }
    public string? Unit { get; set; }
    public decimal? UnitPrice { get; set; }
    public decimal? Tax { get; set; }
    public decimal? Total { get; set; }
}

public class InvoiceLineItemParser
{
    private record Cell(string Text, double Left, double Right);
    private record Column(string Role, double Left, double Right);

    // Order matters: "Gesamtpreis" must hit Total before "preis" hits UnitPrice.
    private static readonly (string Role, string[] Exact, string[] Contains)[] RoleRules =
    {
        ("Total",       Array.Empty<string>(), new[] { "gesamt", "total", "betrag", "amount", "summe" ,"ges. preis"}),
        ("UnitPrice",   Array.Empty<string>(), new[] { "einzel", "e-preis", "preis", "price", "stückpreis","netto" }),
        ("Tax",         new[] { "%" },         new[] { "mwst", "ust", "steuer", "tax", "vat" ,"brutto"}),
        ("Quantity",    Array.Empty<string>(), new[] { "menge", "anzahl", "qty", "quantity","anz" }),
        ("Unit",        new[] { "me", "einheit", "unit", "ve" }, Array.Empty<string>()),
        ("Description", Array.Empty<string>(), new[] { "beschreibung", "bezeichnung", "artikel", "leistung", "description", "item", "produkt" }),
        ("Pos",         new[] { "pos", "pos.", "position", "nr", "nr.", "no", "no.", "#" }, Array.Empty<string>()),
    };

    // A line starting with one of these ends the item table.
    private static readonly string[] StopWords =
    {
        "zwischensumme", "summe", "netto", "gesamt", "total", "subtotal", "mwst", "ust",
        "umsatzsteuer", "zahlbetrag", "rechnungsbetrag", "endbetrag"
    };

    private List<Column>? _columns;
    private bool _finished;
    private LineItem? _current;

    public List<LineItem> Items { get; } = new();

    /// <summary>Feed the words of one page. Call once per page, in order.</summary>
    public void ProcessPage(IEnumerable<PosWord> words)
    {
        if (_finished) return;

        foreach (var line in BuildLines(words))
        {
            // (Re)detect the header. Handles repeated headers on page 2, 3, ...
            var header = TryDetectHeader(line);
            if (header != null)
            {
                _columns = header;
                continue;
            }

            if (_columns == null) continue; // still above the table

            if (IsStopLine(line))
            {
                _finished = true;
                return;
            }

            ParseRow(line);
        }
    }

    // ---------- rows ----------

    private void ParseRow(List<PosWord> line)
    {
        var cells = new Dictionary<string, string>();
        foreach (var w in line)
        {
            string role = _columns![ColumnIndex(w.CenterX)].Role;
            cells[role] = cells.TryGetValue(role, out var s) ? s + " " + w.Text : w.Text;
        }

        string? qtyText = cells.GetValueOrDefault("Quantity");
        decimal? qty = ParseDecimal(qtyText);
        decimal? unitPrice = ParseDecimal(cells.GetValueOrDefault("UnitPrice"));
        decimal? total = ParseDecimal(cells.GetValueOrDefault("Total"));

        bool startsNewItem = qty != null || unitPrice != null || total != null;

        if (startsNewItem)
        {
            string? unit = cells.GetValueOrDefault("Unit");
            if (string.IsNullOrWhiteSpace(unit) && qtyText != null)
            {
                // "2 Stk" in one cell -> unit = "Stk"
                unit = Regex.Replace(qtyText, @"-?\d[\d.,]*", "").Trim();
                if (unit.Length == 0) unit = null;
            }

            _current = new LineItem
            {
                Pos = cells.GetValueOrDefault("Pos"),
                Description = cells.GetValueOrDefault("Description") ?? "",
                Quantity = qty,
                Unit = unit,
                UnitPrice = unitPrice,
                Tax = ParseDecimal(cells.GetValueOrDefault("Tax")),
                Total = total
            };
            Items.Add(_current);
        }
        else if (_current != null && cells.TryGetValue("Description", out var more))
        {
            // Continuation line of a multi-line description
            _current.Description = (_current.Description + " " + more).Trim();
        }
    }

    private int ColumnIndex(double x)
    {
        for (int i = 0; i < _columns!.Count - 1; i++)
        {
            double boundary = (_columns[i].Right + _columns[i + 1].Left) / 2;
            if (x < boundary) return i;
        }
        return _columns.Count - 1;
    }

    private static bool IsStopLine(List<PosWord> line)
    {
        string first = line[0].Text.ToLowerInvariant();
        return StopWords.Any(first.StartsWith);
    }

    // ---------- header ----------

    private static List<Column>? TryDetectHeader(List<PosWord> line)
    {
        var cells = MergeIntoCells(line);
        var roles = cells.Select(c => RoleOf(c.Text)).ToList();

        if (roles.Where(r => r != null).Distinct().Count() < 3) return null;

        // Unmatched header cells (e.g. "Rabatt") become "Other" columns so they don't pollute neighbours.
        return cells.Select((c, i) => new Column(roles[i] ?? "Other", c.Left, c.Right)).ToList();
    }

    private static string? RoleOf(string text)
    {
        string t = text.ToLowerInvariant().Trim();
        foreach (var (role, exact, contains) in RoleRules)
            if (exact.Contains(t) || contains.Any(t.Contains))
                return role;
        return null;
    }

    // Words that are close together belong to one header cell ("Unit" + "price").
    private static List<Cell> MergeIntoCells(List<PosWord> line)
    {
        var cells = new List<Cell>();
        foreach (var w in line)
        {
            if (cells.Count > 0 && w.Left - cells[^1].Right < Math.Max(w.Height, 6) * 0.8)
                cells[^1] = cells[^1] with { Text = cells[^1].Text + " " + w.Text, Right = Math.Max(cells[^1].Right, w.Right) };
            else
                cells.Add(new Cell(w.Text, w.Left, w.Right));
        }
        return cells;
    }

    // ---------- lines ----------

    private static List<List<PosWord>> BuildLines(IEnumerable<PosWord> words)
    {
        var lines = new List<List<PosWord>>();
        foreach (var w in words.OrderBy(w => w.CenterY))
        {
            var last = lines.LastOrDefault();
            if (last != null && Math.Abs(w.CenterY - last.Average(x => x.CenterY)) < Math.Max(w.Height, 4) * 0.5)
                last.Add(w);
            else
                lines.Add(new List<PosWord> { w });
        }
        foreach (var l in lines) l.Sort((a, b) => a.Left.CompareTo(b.Left));
        return lines;
    }

    // ---------- numbers ----------

    /// <summary>Parses "1.234,56", "1,234.56", "19 %", "2 Stk", "12,50 €" ...</summary>
    public static decimal? ParseDecimal(string? s)
    {
        if (string.IsNullOrWhiteSpace(s)) return null;

        var m = Regex.Match(s, @"-?\d[\d.,]*");
        if (!m.Success) return null;

        string n = m.Value.TrimEnd('.', ',');
        int comma = n.LastIndexOf(','), dot = n.LastIndexOf('.');

        if (comma >= 0 && dot >= 0)
            n = comma > dot ? n.Replace(".", "").Replace(',', '.')   // 1.234,56
                            : n.Replace(",", "");                    // 1,234.56
        else if (comma >= 0)
            n = n.Replace(',', '.');                                 // 12,50
        else if (dot >= 0 && Regex.IsMatch(n, @"^-?\d{1,3}(\.\d{3})+$"))
            n = n.Replace(".", "");                                  // 1.234 (German thousands)

        return decimal.TryParse(n, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : null;
    }

    // ---------- adapters ----------

    /// <summary>Digital PDF with text layer.</summary>
    public static List<LineItem> FromPdf(byte[] pdfBytes)
    {
        using var doc = PdfDocument.Open(pdfBytes);
        var parser = new InvoiceLineItemParser();

        foreach (var page in doc.GetPages())
        {
            // PdfPig's origin is bottom-left; flip Y so it grows downwards like the parser expects.
            parser.ProcessPage(page.GetWords().Select(w => new PosWord(
                w.Text,
                w.BoundingBox.Left, w.BoundingBox.Right,
                page.Height - w.BoundingBox.Top, page.Height - w.BoundingBox.Bottom)));
        }
        return parser.Items;
    }

    /// <summary>Scanned image after engine.Process(...). Coordinates are already top-left based.</summary>
    public static List<LineItem> FromTesseract(Tesseract.Page page)
    {
        var words = new List<PosWord>();
        using var it = page.GetIterator();
        it.Begin();
        do
        {
            if (!it.TryGetBoundingBox(PageIteratorLevel.Word, out var b)) continue;
            string? text = it.GetText(PageIteratorLevel.Word)?.Trim();
            if (!string.IsNullOrEmpty(text))
                words.Add(new PosWord(text, b.X1, b.X2, b.Y1, b.Y2));
        } while (it.Next(PageIteratorLevel.Word));

        var parser = new InvoiceLineItemParser();
        parser.ProcessPage(words);
        return parser.Items;
    }
}

// Usage:
//
// var items = InvoiceLineItemParser.FromPdf(pdfBytes);
// foreach (var i in items)
//     Console.WriteLine($"{i.Pos} | {i.Description} | {i.Quantity} {i.Unit} | {i.UnitPrice} | {i.Tax}% | {i.Total}");
//
// Sanity check: sum(items.Total) should be close to the invoice's net total.
