using System.IO;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Serilog;
using OemCodeAnalyzer.App.Services;
using OemCodeAnalyzer.App.ViewModels;
using OemCodeAnalyzer.App.Views;
using OemCodeAnalyzer.Core.Analysis;
using OemCodeAnalyzer.Core.Matching;
using OemCodeAnalyzer.Core.ProductCards;
using OemCodeAnalyzer.Infrastructure;

namespace OemCodeAnalyzer.App;

/// <summary>Dependency injection setup of the whole application.</summary>
public static class AppServices
{
    /// <summary>Folder with the application logs (%LocalAppData%\OemCodeAnalyzer\Logs).</summary>
    public static string LogDirectory { get; } =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "OemCodeAnalyzer", "Logs");

    public static IServiceCollection AddApplication(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddSerilog(logger => logger
            .MinimumLevel.Information()
            .WriteTo.File(
                Path.Combine(LogDirectory, "oemcodeanalyzer-.log"),
                rollingInterval: RollingInterval.Day,
                retainedFileCountLimit: 30,
                formatProvider: System.Globalization.CultureInfo.InvariantCulture,
                outputTemplate: "{Timestamp:yyyy-MM-dd HH:mm:ss.fff} [{Level:u3}] {SourceContext}: {Message:lj}{NewLine}{Exception}"));

        // Core
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton(configuration.GetSection(AnalysisOptions.SectionName).Get<AnalysisOptions>() ?? new AnalysisOptions());
        services.AddSingleton<OemIndexProvider>();
        services.AddSingleton<CodeAnalyzer>();
        services.AddSingleton(configuration.GetSection(ProductCardOptions.SectionName).Get<ProductCardOptions>() ?? new ProductCardOptions());
        services.AddSingleton<ProducerCatalog>();
        services.AddSingleton<ProductCardService>();

        // Infrastructure (SQL Server, XL API, spreadsheets)
        services.AddInfrastructure();

        // UI
        services.AddSingleton<IDialogService, DialogService>();
        services.AddSingleton<ProductCardDefaults>();
        services.AddSingleton<ProductImageCache>();
        services.AddSingleton<CreateProductViewModelFactory>();
        services.AddSingleton<MainViewModel>();
        services.AddSingleton<MainWindow>();

        return services;
    }
}
