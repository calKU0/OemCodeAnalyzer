using System.Globalization;
using System.Windows;
using System.Windows.Markup;
using System.Windows.Threading;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Serilog;
using OemCodeAnalyzer.App.Common;
using OemCodeAnalyzer.App.ViewModels;
using OemCodeAnalyzer.App.Views;
using OemCodeAnalyzer.Core.Abstractions;

namespace OemCodeAnalyzer.App;

public partial class App : Application
{
    private IHost? _host;
    private ILogger<App>? _logger;

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // Numbers and dates in bindings use the user's regional settings (e.g. "1 234,50").
        FrameworkElement.LanguageProperty.OverrideMetadata(
            typeof(FrameworkElement),
            new FrameworkPropertyMetadata(XmlLanguage.GetLanguage(CultureInfo.CurrentCulture.IetfLanguageTag)));

        // Windows larger than a small screen are shrunk to it (their content scrolls).
        WindowFit.Register();

        _host = CreateHost();
        _logger = _host.Services.GetRequiredService<ILogger<App>>();
        DispatcherUnhandledException += OnDispatcherUnhandledException;
        TaskScheduler.UnobservedTaskException += (_, args) =>
        {
            _logger.LogError(args.Exception, "Unobserved task exception");
            args.SetObserved();
        };

        var window = _host.Services.GetRequiredService<MainWindow>();
        MainWindow = window;
        window.Closed += (_, _) => Shutdown();
        window.Show();

        var viewModel = _host.Services.GetRequiredService<MainViewModel>();
        if (!await viewModel.InitializeAsync())
        {
            Shutdown();
            return;
        }

        // A spreadsheet passed on the command line ("Open with…", or a file dropped on the exe) is loaded right away.
        if (e.Args.FirstOrDefault(System.IO.File.Exists) is { } path)
        {
            await viewModel.LoadDroppedFileAsync(path);
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        if (_host is not null)
        {
            try
            {
                // Log out from XL before the XL API thread is disposed together with the host.
                _host.Services.GetRequiredService<ISessionService>().StopAsync().Wait(TimeSpan.FromSeconds(10));
            }
            catch (Exception ex)
            {
                _logger?.LogWarning(ex, "Closing the XL session failed");
            }

            _host.Dispose();
        }

        Log.CloseAndFlush();
        base.OnExit(e);
    }

    private static IHost CreateHost()
    {
        // Command line arguments are file paths, not configuration.
        var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
        {
            ContentRootPath = AppContext.BaseDirectory,
        });

        builder.Configuration.AddJsonFile("appsettings.local.json", optional: true, reloadOnChange: false);
        builder.Services.AddApplication(builder.Configuration);
        return builder.Build();
    }

    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        _logger?.LogError(e.Exception, "Unhandled UI exception");
        MessageBox.Show(
            $"Wystąpił nieoczekiwany błąd:\n\n{e.Exception.Message}\n\nSzczegóły zapisano w logu:\n{AppServices.LogDirectory}",
            "OEM Code Analyzer - błąd",
            MessageBoxButton.OK,
            MessageBoxImage.Error);
        e.Handled = true;
    }
}
