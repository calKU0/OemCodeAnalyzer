using Microsoft.Extensions.DependencyInjection;
using OemCodeAnalyzer.Core.Abstractions;
using OemCodeAnalyzer.Infrastructure.Configuration;
using OemCodeAnalyzer.Infrastructure.Spreadsheets;
using OemCodeAnalyzer.Infrastructure.Sql;
using OemCodeAnalyzer.Infrastructure.Xl;

namespace OemCodeAnalyzer.Infrastructure;

public static class DependencyInjection
{
    /// <summary>Registers SQL Server, Comarch ERP XL API and spreadsheet implementations.</summary>
    public static IServiceCollection AddInfrastructure(this IServiceCollection services)
    {
        services.AddOptions<XlOptions>().BindConfiguration(XlOptions.SectionName);
        services.AddOptions<SqlOptions>().BindConfiguration(SqlOptions.SectionName);

        services.AddSingleton<ErpContext>();
        services.AddSingleton<SqlConnectionFactory>();
        services.AddSingleton<IXlClient, XlClient>();
        services.AddSingleton<ISessionService, ErpSessionService>();
        services.AddSingleton<IProductRepository, ProductRepository>();
        services.AddSingleton<ICatalogRepository, CatalogRepository>();
        services.AddSingleton<IProductImageProvider, ProductImageProvider>();
        services.AddSingleton<ISourceFileReader, ExcelSourceFileReader>();
        services.AddSingleton<IAnalysisExporter, ExcelAnalysisExporter>();

        return services;
    }
}
