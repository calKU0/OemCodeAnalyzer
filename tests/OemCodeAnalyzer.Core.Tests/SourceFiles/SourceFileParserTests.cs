using OemCodeAnalyzer.Core.SourceFiles;

namespace OemCodeAnalyzer.Core.Tests.SourceFiles;

public class SourceFileParserTests
{
    private static SheetRow Row(int number, params object?[] cells) => new(number, cells);

    private static SheetRow Header => Row(1, "Kod dostawcy", "OEM", "Cena", "Zastosowanie");

    [Fact]
    public void Reads_columns_and_cleans_codes()
    {
        var file = SourceFileParser.Parse(@"C:\a\plik.xlsx",
        [
            Header,
            Row(2, " AB-1\r\n", "oem 1\t", "12,50", "Claas"),
            Row(3, "AB-2", 12345678d, 7.25d, null),
        ]);

        Assert.Equal("plik.xlsx", file.FileName);
        Assert.Empty(file.IncompleteRows);
        Assert.Collection(file.Rows,
            r =>
            {
                Assert.Equal("AB-1", r.SupplierCode);
                Assert.Equal("oem 1", r.OemCode);
                Assert.Equal(12.50m, r.PurchasePrice);
                Assert.Equal("Claas", r.Application);
            },
            r =>
            {
                Assert.Equal("12345678", r.OemCode);
                Assert.Equal(7.25m, r.PurchasePrice);
                Assert.Equal(string.Empty, r.Application);
            });
    }

    [Fact]
    public void Skips_empty_rows_and_reports_incomplete_ones()
    {
        var file = SourceFileParser.Parse("x.xlsx",
        [
            Header,
            Row(2, "A", "1"),
            Row(3, null, null, null, null),
            Row(4, "B", null, "5"),
            Row(5, null, "2"),
            Row(6, null, null, "9"),
            Row(7, "C", "3"),
        ]);

        Assert.Equal(["A", "C"], file.Rows.Select(r => r.SupplierCode));
        Assert.Equal([4, 5, 6], file.IncompleteRows);
    }

    [Fact]
    public void Keeps_text_of_a_price_that_is_not_a_number()
    {
        var file = SourceFileParser.Parse("x.xlsx", [Header, Row(2, "A", "1", "na zapytanie")]);

        var row = Assert.Single(file.Rows);
        Assert.Null(row.PurchasePrice);
        Assert.Equal("na zapytanie", row.PurchasePriceText);
    }

    [Fact]
    public void Table_may_start_below_and_right_of_A1()
    {
        // Like the sample file from users: column A and the first rows are empty.
        var file = SourceFileParser.Parse("x.xlsx",
        [
            Row(1),
            Row(2, null, null, null),
            Row(3, null, "Kod dostawcy", "OEM", "CENA", "Marka"),
            Row(4, null, "AE50444", 71386962d, null, "AGCO"),
            Row(5, "", "AE76839", "ASX120", "9,99", "CASE"),
        ]);

        Assert.Empty(file.IncompleteRows);
        Assert.Collection(file.Rows,
            r =>
            {
                Assert.Equal(4, r.RowNumber);
                Assert.Equal("AE50444", r.SupplierCode);
                Assert.Equal("71386962", r.OemCode);
                Assert.Null(r.PurchasePrice);
                Assert.Equal("AGCO", r.Application);
            },
            r =>
            {
                Assert.Equal("ASX120", r.OemCode);
                Assert.Equal(9.99m, r.PurchasePrice);
            });
    }

    [Fact]
    public void Title_above_and_notes_left_of_the_table_are_ignored()
    {
        var file = SourceFileParser.Parse("plik.xlsx",
        [
            Row(1, "Cennik 2026"),
            Row(3, null, "Kod dostawcy", "OEM", "Cena", "Zastosowanie"),
            Row(4, null, "AB-1", "OEM1", 10d, "CLAAS"),
            Row(6, "Uwaga: ceny netto"),
        ]);

        var row = Assert.Single(file.Rows);
        Assert.Equal("AB-1", row.SupplierCode);
        Assert.Equal("OEM1", row.OemCode);
        Assert.Equal(10m, row.PurchasePrice);
        Assert.Empty(file.IncompleteRows);
    }

    [Fact]
    public void Empty_sheet_has_no_rows() =>
        Assert.Empty(SourceFileParser.Parse("x.xlsx", [Row(1), Row(2, null, " ")]).Rows);
}
