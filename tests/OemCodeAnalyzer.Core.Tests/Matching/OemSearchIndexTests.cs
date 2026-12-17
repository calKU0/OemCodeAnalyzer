using OemCodeAnalyzer.Core.Abstractions;
using OemCodeAnalyzer.Core.Matching;

namespace OemCodeAnalyzer.Core.Tests.Matching;

public class OemSearchIndexTests
{
    private static readonly OemIndexEntry[] Entries =
    [
        new(1, "ABC123"),
        new(1, "XYZ-9"),
        new(2, "abc1234"),
        new(3, "Filtr oleju 0001 ABC"),
        new(4, "   "),
        new(5, "123"),
    ];

    [Theory]
    [InlineData(1 << 20)]
    [InlineData(8)]
    [InlineData(1)]
    public void Finds_products_containing_the_term_case_insensitively(int segmentLength)
    {
        var index = new OemSearchIndex(Entries, DateTimeOffset.UnixEpoch, segmentLength);

        Assert.Equal([1, 2], index.Find("abc123").Order());
        Assert.Equal([1, 2, 5], index.Find("123").Order());
        Assert.Equal([1, 2, 3], index.Find("ABC").Order());
        Assert.Equal([1], index.Find("xyz-9"));
        Assert.Empty(index.Find("nie ma"));
    }

    [Fact]
    public void Each_product_is_returned_once_even_when_several_of_its_texts_match()
    {
        var index = new OemSearchIndex([new(1, "A1"), new(1, "A12"), new(1, "XA1")], DateTimeOffset.UnixEpoch);

        Assert.Equal([1], index.Find("A1"));
        Assert.Equal(1, index.ProductCount);
    }

    [Fact]
    public void Term_does_not_match_across_two_products()
    {
        // "...AB" + "CD..." must not be found as "ABCD".
        var index = new OemSearchIndex([new(1, "XAB"), new(2, "CDX")], DateTimeOffset.UnixEpoch);

        Assert.Empty(index.Find("ABCD"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public void Empty_term_finds_nothing(string? term)
    {
        // The previous version searched LIKE '%%' for an empty OEM, which matched every product.
        var index = new OemSearchIndex(Entries, DateTimeOffset.UnixEpoch);

        Assert.Empty(index.Find(term!));
    }

    [Fact]
    public void Respects_max_results()
    {
        var index = new OemSearchIndex(Entries, DateTimeOffset.UnixEpoch);

        Assert.Equal(2, index.Find("1", maxResults: 2).Count);
    }

    [Fact]
    public void Splits_texts_into_segments()
    {
        var index = new OemSearchIndex(Entries, DateTimeOffset.UnixEpoch, segmentLength: 8);

        Assert.True(index.SegmentCount > 1);
        Assert.Equal(4, index.ProductCount);
    }
}
