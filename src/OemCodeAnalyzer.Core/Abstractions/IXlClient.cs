namespace OemCodeAnalyzer.Core.Abstractions;

/// <summary>Comarch ERP XL API. Calls are executed one at a time on a dedicated thread.</summary>
public interface IXlClient
{
    Task<XlSessionInfo> LoginAsync(CancellationToken cancellationToken = default);

    Task LogoutAsync();

    /// <summary>Opens the product card in XL and waits until the user closes it.</summary>
    /// <exception cref="XlApiException">The card could not be opened.</exception>
    Task ShowProductAsync(int productId);

    /// <summary>Opens the XL product list in selection mode. Returns the id of the chosen product or null.</summary>
    /// <exception cref="XlApiException">The list could not be opened.</exception>
    Task<int?> PickProductAsync();

    /// <summary>Opens the XL contractor list in selection mode. Returns the id of the chosen contractor or null.</summary>
    /// <exception cref="XlApiException">The list could not be opened.</exception>
    Task<int?> PickContractorAsync();

    /// <summary>Opens the XL product group tree in selection mode. Returns the id of the chosen group or null.</summary>
    /// <exception cref="XlApiException">The list could not be opened.</exception>
    Task<int?> PickProductGroupAsync();

    /// <summary>Creates a product card with its supplier (and EAN when <see cref="XlProductCard.EanRange"/> &gt; 0).</summary>
    /// <exception cref="XlApiException">The card was not created.</exception>
    Task<XlProductCardResult> CreateProductAsync(XlProductCard card);
}
