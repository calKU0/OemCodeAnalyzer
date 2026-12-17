using OemCodeAnalyzer.Core.Domain;
using OemCodeAnalyzer.Core.ProductCards;

namespace OemCodeAnalyzer.Core.Tests.ProductCards;

public class ProducerMatcherTests
{
    private static readonly Contractor[] Producers =
    [
        new(1, "AGCO-PRODUCENT", "AGCO"),
        new(2, "CASE PRODUCENT", "CASE"),
        new(3, "CASE IH", "CASE IH"),
        new(4, "CLAAS-1", "CLAAS"),
        new(5, "CLAAS-2", "CLAAS"),
    ];

    [Theory]
    [InlineData("AGCO", 1)]
    [InlineData(" agco ", 1)]
    [InlineData("CASE", 2)]
    [InlineData("Case IH", 3)]
    public void Matches_whole_name_or_acronym_without_suffix(string brand, int expected) =>
        Assert.Equal(expected, ProducerMatcher.Match(Producers, brand)?.Id);

    [Theory]
    [InlineData("CLAAS")] // ambiguous
    [InlineData("CAS")]
    [InlineData("")]
    [InlineData(null)]
    public void Returns_null_when_not_unambiguous(string? brand) =>
        Assert.Null(ProducerMatcher.Match(Producers, brand));
}
