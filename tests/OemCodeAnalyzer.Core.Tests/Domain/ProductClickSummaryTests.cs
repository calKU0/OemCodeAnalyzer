using OemCodeAnalyzer.Core.Domain;

namespace OemCodeAnalyzer.Core.Tests.Domain;

public class ProductClickSummaryTests
{
    [Fact]
    public void Sums_clicks_counts_customers_and_finds_top_phrase()
    {
        ProductClick[] clicks =
        [
            new(null, "Firma A", "Jan", "filtr", 3),
            new(null, "firma a", "Ola", "FILTR ", 2),
            new(null, "Firma B", "", "pasek", 1),
            new(null, "", "", "", 4),
        ];

        var summary = ProductClickSummary.From(clicks);

        Assert.Equal(10, summary.TotalClicks);
        Assert.Equal(2, summary.Customers);
        Assert.Equal("filtr", summary.TopPhrase, ignoreCase: true);
        Assert.Equal(5, summary.TopPhraseCount);
    }

    [Fact]
    public void Top_phrase_is_chosen_by_clicks_not_by_rows()
    {
        ProductClick[] clicks =
        [
            new(null, "A", "", "filtr", 1),
            new(null, "B", "", "filtr", 1),
            new(null, "C", "", "pasek", 50),
        ];

        var summary = ProductClickSummary.From(clicks);

        Assert.Equal("pasek", summary.TopPhrase);
        Assert.Equal(50, summary.TopPhraseCount);
    }

    [Fact]
    public void Empty_list_has_no_top_phrase()
    {
        var summary = ProductClickSummary.From([]);

        Assert.Equal(0, summary.TotalClicks);
        Assert.Null(summary.TopPhrase);
    }
}
