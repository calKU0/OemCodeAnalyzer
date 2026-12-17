using Microsoft.Extensions.Logging;
using OemCodeAnalyzer.Core.Abstractions;
using OemCodeAnalyzer.Core.Domain;
using OemCodeAnalyzer.Core.Matching;

namespace OemCodeAnalyzer.Core.ProductCards;

/// <summary>Result of <see cref="ProductCardService.CreateAsync"/>.</summary>
/// <param name="Product">The created product.</param>
/// <param name="Warnings">Problems that did not prevent creating the card (supplier, OEM numbers).</param>
public sealed record ProductCardResult(ProductInfo Product, IReadOnlyList<string> Warnings);

/// <summary>Raised when a product card cannot be created; the message is meant for the user.</summary>
public sealed class ProductCardException(string message, Exception? innerException = null) : Exception(message, innerException);

/// <summary>
/// Creates product cards in XL: card with EAN and supplier through the XL API, then the OEM numbers in dbo.TwrKodyOEM.
/// </summary>
/// <remarks>
/// The previous version inserted OEM numbers without column names into a table that has since got a new column and
/// required a "Grupa 6.1" value that was never filled - so it could not create any card (the window was also no longer reachable).
/// </remarks>
public sealed class ProductCardService(
    IXlClient xl,
    ICatalogRepository catalog,
    IProductRepository products,
    OemIndexProvider oemIndex,
    ProductCardOptions options,
    ILogger<ProductCardService> logger)
{
    public async Task<ProductCardResult> CreateAsync(NewProductCard card, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(card);

        var errors = NewProductCardValidator.Validate(card);
        if (errors.Count > 0)
        {
            throw new ProductCardException(string.Join(Environment.NewLine, errors));
        }

        var code = card.Code.Trim();
        if (await catalog.FindProductIdAsync(code, cancellationToken).ConfigureAwait(false) is not null)
        {
            throw new ProductCardException($"Towar o kodzie {code} już istnieje w Comarch ERP XL.");
        }

        cancellationToken.ThrowIfCancellationRequested();

        // From here on the operation is not cancelled - the card would exist without its OEM numbers.
        XlProductCardResult xlResult;
        try
        {
            xlResult = await xl.CreateProductAsync(new XlProductCard(
                code,
                card.Name.Trim(),
                card.Group!.Id,
                card.PcnCode.Trim(),
                options.EanRange,
                card.Supplier!.Id,
                card.SupplierCode.Trim(),
                card.PurchasePrice,
                card.Currency.Trim().ToUpperInvariant())).ConfigureAwait(false);
        }
        catch (XlApiException ex)
        {
            throw new ProductCardException($"Nie założono karty towaru: {ex.Message}", ex);
        }

        var warnings = new List<string>();
        if (xlResult.SupplierError is not null)
        {
            warnings.Add($"Nie dodano dostawcy {card.Supplier.Acronym} do karty: {xlResult.SupplierError}");
        }

        // From here on the card exists in XL - errors must say so, otherwise the user would try to create it again.
        int? foundId;
        try
        {
            foundId = await catalog.FindProductIdAsync(code, CancellationToken.None).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Product card {Code} was created, but reading it back failed", code);
            throw new ProductCardException(
                $"Karta {code} została założona w Comarch ERP XL, ale nie udało się jej odczytać z bazy danych ({ex.Message}). " +
                "Nie zakładaj jej ponownie - numery OEM dopisz w XL.", ex);
        }

        var productId = foundId
            ?? throw new ProductCardException($"Karta {code} została założona, ale nie udało się jej odnaleźć w bazie danych. Nie zakładaj jej ponownie - numery OEM dopisz w XL.");

        var oems = card.Oems.Select(o => o with { Code = o.Code.Trim() }).ToList();
        if (oems.Count > 0)
        {
            try
            {
                await catalog.AddOemNumbersAsync(productId, oems, CancellationToken.None).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Saving OEM numbers of product {ProductId} failed", productId);
                warnings.Add($"Nie zapisano numerów OEM: {ex.Message}");
            }
        }

        // New OEM numbers must be found by the next analysis.
        oemIndex.Invalidate();

        ProductInfo? product = null;
        try
        {
            product = (await products.GetProductsAsync([productId], CancellationToken.None).ConfigureAwait(false)).GetValueOrDefault(productId);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Loading details of the new product {ProductId} failed", productId);
            warnings.Add($"Nie pobrano danych nowej karty: {ex.Message}");
        }

        product ??= new ProductInfo { Id = productId, Code = code, Name = card.Name.Trim() };

        logger.LogInformation("Created product card {Code} ({ProductId}) with {Oems} OEM numbers", code, productId, oems.Count);
        return new ProductCardResult(product, warnings);
    }
}
