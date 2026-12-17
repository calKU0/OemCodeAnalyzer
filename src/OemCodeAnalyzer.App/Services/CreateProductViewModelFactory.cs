using Microsoft.Extensions.Logging;
using OemCodeAnalyzer.App.ViewModels;
using OemCodeAnalyzer.Core.Abstractions;
using OemCodeAnalyzer.Core.Domain;
using OemCodeAnalyzer.Core.ProductCards;

namespace OemCodeAnalyzer.App.Services;

/// <summary>Creates <see cref="CreateProductViewModel"/>s with their dependencies.</summary>
public sealed class CreateProductViewModelFactory(
    ProductCardService service,
    ProducerCatalog producers,
    ICatalogRepository catalog,
    IXlClient xl,
    IDialogService dialogs,
    ProductCardOptions options,
    ProductCardDefaults defaults,
    ILogger<CreateProductViewModel> logger)
{
    public CreateProductViewModel Create(CodeGroup group) =>
        new(group, service, producers, catalog, xl, dialogs, options, defaults, logger);
}
