using Microsoft.Extensions.Logging.Abstractions;
using OemCodeAnalyzer.Core.Abstractions;
using OemCodeAnalyzer.Core.Analysis;
using OemCodeAnalyzer.Core.Domain;
using OemCodeAnalyzer.Core.Matching;
using OemCodeAnalyzer.Core.ProductCards;

namespace OemCodeAnalyzer.Core.Tests.ProductCards;

public class ProductCardServiceTests
{
    private readonly FakeXl _xl = new();
    private readonly FakeCatalog _catalog = new();
    private readonly FakeProducts _products = new();

    private ProductCardService CreateService() => new(
        _xl, _catalog, _products,
        new OemIndexProvider(_products, new AnalysisOptions(), TimeProvider.System, NullLogger<OemIndexProvider>.Instance),
        new ProductCardOptions { EanRange = 1 },
        NullLogger<ProductCardService>.Instance);

    private static NewProductCard Card() => new()
    {
        Code = " NEW.01 ",
        Name = "Nowy towar",
        Group = new ProductGroup(10, "A/B"),
        PcnCode = "84339000",
        Supplier = new Contractor(5, "ALASKA", "Alaska"),
        SupplierCode = "AE1",
        PurchasePrice = 3.5m,
        Currency = "eur",
        Oems = [new NewOemNumber(" 123 ", new Contractor(7, "AGCO-PRODUCENT", "AGCO"), true, false)],
    };

    [Fact]
    public async Task Creates_card_saves_oems_and_returns_product()
    {
        _catalog.CreatedId = 900;

        var result = await CreateService().CreateAsync(Card());

        Assert.Equal(900, result.Product.Id);
        Assert.Empty(result.Warnings);
        var sent = Assert.Single(_xl.Created);
        Assert.Equal("NEW.01", sent.Code);
        Assert.Equal("EUR", sent.Currency);
        Assert.Equal(10, sent.GroupId);
        Assert.Equal(5, sent.SupplierId);
        Assert.Equal(1, sent.EanRange);
        var oem = Assert.Single(_catalog.SavedOems);
        Assert.Equal("123", oem.Code);
        Assert.Equal(7, oem.Producer?.Id);
    }

    [Fact]
    public async Task Existing_code_is_rejected_before_calling_xl()
    {
        _catalog.Existing.Add("NEW.01");

        var ex = await Assert.ThrowsAsync<ProductCardException>(() => CreateService().CreateAsync(Card()));

        Assert.Contains("już istnieje", ex.Message, StringComparison.Ordinal);
        Assert.Empty(_xl.Created);
    }

    [Fact]
    public async Task Invalid_card_is_rejected_before_calling_xl()
    {
        await Assert.ThrowsAsync<ProductCardException>(() => CreateService().CreateAsync(Card() with { Group = null }));
        Assert.Empty(_xl.Created);
    }

    [Fact]
    public async Task Supplier_and_oem_problems_are_warnings()
    {
        _catalog.CreatedId = 901;
        _catalog.FailOems = true;
        _xl.SupplierError = "kod błędu 5";

        var result = await CreateService().CreateAsync(Card());

        Assert.Equal(2, result.Warnings.Count);
    }

    [Fact]
    public async Task Xl_error_is_reported()
    {
        _xl.Error = new XlApiException("brak uprawnień", 3);

        var ex = await Assert.ThrowsAsync<ProductCardException>(() => CreateService().CreateAsync(Card()));

        Assert.Contains("brak uprawnień", ex.Message, StringComparison.Ordinal);
    }

    private sealed class FakeXl : IXlClient
    {
        public List<XlProductCard> Created { get; } = [];

        public string? SupplierError { get; set; }

        public XlApiException? Error { get; set; }

        public Task<XlProductCardResult> CreateProductAsync(XlProductCard card)
        {
            if (Error is not null)
            {
                throw Error;
            }

            Created.Add(card);
            return Task.FromResult(new XlProductCardResult(SupplierError));
        }

        public Task<XlSessionInfo> LoginAsync(CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task LogoutAsync() => Task.CompletedTask;

        public Task ShowProductAsync(int productId) => Task.CompletedTask;

        public Task<int?> PickProductAsync() => Task.FromResult<int?>(null);

        public Task<int?> PickContractorAsync() => Task.FromResult<int?>(null);

        public Task<int?> PickProductGroupAsync() => Task.FromResult<int?>(null);
    }

    private sealed class FakeCatalog : ICatalogRepository
    {
        private bool _created;

        public HashSet<string> Existing { get; } = new(StringComparer.OrdinalIgnoreCase);

        public int CreatedId { get; set; }

        public bool FailOems { get; set; }

        public List<NewOemNumber> SavedOems { get; } = [];

        public Task<int?> FindProductIdAsync(string code, CancellationToken cancellationToken = default)
        {
            if (Existing.Contains(code))
            {
                return Task.FromResult<int?>(1);
            }

            // The first lookup checks the code is free, the second one finds the created card.
            var result = _created ? CreatedId : (int?)null;
            _created = true;
            return Task.FromResult(result);
        }

        public Task AddOemNumbersAsync(int productId, IReadOnlyCollection<NewOemNumber> oems, CancellationToken cancellationToken = default)
        {
            if (FailOems)
            {
                throw new InvalidOperationException("timeout");
            }

            SavedOems.AddRange(oems);
            return Task.CompletedTask;
        }

        public Task<IReadOnlyList<Contractor>> GetProducersAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Contractor>>([]);

        public Task<Contractor?> GetContractorAsync(int contractorId, CancellationToken cancellationToken = default) =>
            Task.FromResult<Contractor?>(null);

        public Task<ProductGroup?> GetProductGroupAsync(int groupId, CancellationToken cancellationToken = default) =>
            Task.FromResult<ProductGroup?>(null);
    }

    private sealed class FakeProducts : IProductRepository
    {
        public Task<IReadOnlyList<OemIndexEntry>> LoadIndexEntriesAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<OemIndexEntry>>([]);

        public Task<IReadOnlyDictionary<int, ProductInfo>> GetProductsAsync(IReadOnlyCollection<int> productIds, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyDictionary<int, ProductInfo>>(productIds.ToDictionary(id => id, id => new ProductInfo { Id = id, Code = "NEW.01", Name = "Nowy towar" }));

        public Task<IReadOnlyDictionary<string, int>> GetSearchCountsAsync(IReadOnlyCollection<string> oemCodes, DateTime since, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyDictionary<string, int>>(new Dictionary<string, int>());

        public Task<IReadOnlyList<ProductClick>> GetProductClicksAsync(int productId, DateTime since, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<ProductClick>>([]);
    }
}
