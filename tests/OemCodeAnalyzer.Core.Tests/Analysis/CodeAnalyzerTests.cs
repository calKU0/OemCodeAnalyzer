using OemCodeAnalyzer.Core.Analysis;
using OemCodeAnalyzer.Core.Domain;

namespace OemCodeAnalyzer.Core.Tests.Analysis;

public class CodeAnalyzerTests
{
    private static SourceRow Row(string supplier, string oem, decimal? price = null, string application = "") =>
        new(0, supplier, oem, price, price?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? string.Empty, application);

    private static ProductInfo Product(int id, string code) => new() { Id = id, Code = code, Name = $"Towar {code}" };

    [Fact]
    public void Groups_rows_by_supplier_code_and_orders_candidates_by_matched_oems()
    {
        var rows = new[]
        {
            Row("S1", "O1", 10m, "Claas"),
            Row("s1", "O2", 11m, "John Deere"),
            Row("S1", "O1", null, "Claas"),
            Row("S2", "O3"),
        };
        var hits = new Dictionary<string, IReadOnlyList<int>>(StringComparer.OrdinalIgnoreCase)
        {
            ["O1"] = [1, 2],
            ["O2"] = [2, 99], // 99 has no details (e.g. inactive) and is skipped
        };
        var details = new Dictionary<int, ProductInfo> { [1] = Product(1, "B"), [2] = Product(2, "C") };
        var searches = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { ["O1"] = 5, ["O2"] = 3, ["O3"] = 1 };

        var groups = CodeAnalyzer.BuildGroups(rows, hits, details, searches);

        Assert.Equal(2, groups.Count);

        var first = groups[0];
        Assert.Equal("S1", first.SupplierCode);
        Assert.Equal(10m, first.PurchasePrice);
        Assert.Equal(["O1", "O2"], first.Oems.Select(o => o.Code));
        Assert.Equal(8, first.TotalSearches); // each distinct OEM counted once
        Assert.Equal(1, first.Oems.Single(o => o.Code == "O2").MatchedProducts);
        Assert.Equal([2, 1], first.Candidates.Select(c => c.Product.Id)); // product 2 matches both OEMs

        var second = groups[1];
        Assert.Empty(second.Candidates);
        Assert.Equal(1, second.TotalSearches);
    }

    [Fact]
    public void Manually_added_candidate_is_not_duplicated()
    {
        var group = CodeAnalyzer.BuildGroups([Row("S", "O")], new Dictionary<string, IReadOnlyList<int>>(),
            new Dictionary<int, ProductInfo>(), new Dictionary<string, int>()).Single();

        var product = Product(7, "X");
        group.AddManualCandidate(product);
        group.AddManualCandidate(product);

        var candidate = Assert.Single(group.Candidates);
        Assert.True(candidate.IsAddedManually);
    }
}
