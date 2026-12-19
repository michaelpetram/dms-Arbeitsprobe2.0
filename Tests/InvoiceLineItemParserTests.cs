// Pure logic tests: no PDF, no OCR, no database. They run in milliseconds.
// Words are built by hand with coordinates (Y grows downwards, like the parser expects).
//
// Column layout used below (x ranges):
//   Pos 10-30 | Beschreibung 50-130 | Menge 250-290 | Einzelpreis 320-380 | Gesamt 420-470

public class InvoiceLineItemParserTests
{
    private static PosWord W(string text, double left, double right, double top) =>
        new(text, left, right, top, top + 10);

    private static List<PosWord> Header(double top) => new()
    {
        W("Pos", 10, 30, top), W("Beschreibung", 50, 130, top), W("Menge", 250, 290, top),
        W("Einzelpreis", 320, 380, top), W("Gesamt", 420, 470, top)
    };

    private static List<PosWord> Item(string pos, string description, string qty, string unitPrice, string total, double top) => new()
    {
        W(pos, 15, 22, top), W(description, 50, 110, top), W(qty, 270, 276, top),
        W(unitPrice, 340, 378, top), W(total, 430, 468, top)
    };

    // ---------- line items ----------

    [Fact]
    public void Parses_items_and_joins_multiline_description()
    {
        var words = new List<PosWord>
        {
            // text above the table must be ignored
            W("Rechnung", 10, 80, 40), W("RE-2024-0815", 86, 170, 40)
        };
        words.AddRange(Header(100));
        words.AddRange(Item("1", "Beratung", "2", "95,00", "190,00", 130));
        words.AddRange(Item("2", "Reisekosten", "1", "50,50", "50,50", 160));
        words.Add(W("Hotel", 50, 80, 190));          // continuation line: only a description
        words.Add(W("Muenchen", 86, 140, 190));

        var parser = new InvoiceLineItemParser();
        parser.ProcessPage(words);

        Assert.Equal(2, parser.Items.Count);

        var first = parser.Items[0];
        Assert.Equal("1", first.Pos);
        Assert.Equal("Beratung", first.Description);
        Assert.Equal(2m, first.Quantity);
        Assert.Equal(95.00m, first.UnitPrice);
        Assert.Equal(190.00m, first.Total);

        var second = parser.Items[1];
        Assert.Equal("Reisekosten Hotel Muenchen", second.Description);
        Assert.Equal(50.50m, second.Total);
    }

    [Fact]
    public void Stops_at_the_totals_block()
    {
        var words = new List<PosWord>();
        words.AddRange(Header(100));
        words.AddRange(Item("1", "Beratung", "2", "95,00", "190,00", 130));
        words.Add(W("Summe", 320, 360, 200));        // totals line ends the table
        words.Add(W("190,00", 430, 468, 200));
        words.AddRange(Item("3", "Ignored", "1", "1,00", "1,00", 230));   // must not be parsed

        var parser = new InvoiceLineItemParser();
        parser.ProcessPage(words);

        var only = Assert.Single(parser.Items);
        Assert.Equal("Beratung", only.Description);
    }

    [Fact]
    public void Continues_on_the_next_page_without_a_repeated_header()
    {
        var page1 = new List<PosWord>();
        page1.AddRange(Header(100));
        page1.AddRange(Item("1", "Beratung", "2", "95,00", "190,00", 130));

        var page2 = new List<PosWord>();             // no header on this page
        page2.AddRange(Item("2", "Lizenz", "1", "10,00", "10,00", 60));

        var parser = new InvoiceLineItemParser();
        parser.ProcessPage(page1);
        parser.ProcessPage(page2);

        Assert.Equal(2, parser.Items.Count);
        Assert.Equal("Lizenz", parser.Items[1].Description);
    }

    [Fact]
    public void Returns_no_items_when_there_is_no_table_header()
    {
        var parser = new InvoiceLineItemParser();
        parser.ProcessPage(Item("1", "Beratung", "2", "95,00", "190,00", 130));

        Assert.Empty(parser.Items);
    }

    // ---------- number parsing ----------

    [Theory]
    [InlineData("1.234,56", "1234.56")]   // German
    [InlineData("1,234.56", "1234.56")]   // English
    [InlineData("12,50", "12.50")]
    [InlineData("12.5", "12.5")]
    [InlineData("1.234", "1234")]         // German thousands separator
    [InlineData("19 %", "19")]
    [InlineData("2 Stk", "2")]
    [InlineData("€ 7,00", "7")]
    [InlineData("-5,25", "-5.25")]
    public void ParseDecimal_handles_german_and_english_formats(string input, string expected)
    {
        var result = InvoiceLineItemParser.ParseDecimal(input);

        Assert.Equal(decimal.Parse(expected, System.Globalization.CultureInfo.InvariantCulture), result);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("abc")]
    public void ParseDecimal_returns_null_for_non_numbers(string? input)
    {
        Assert.Null(InvoiceLineItemParser.ParseDecimal(input));
    }
}
