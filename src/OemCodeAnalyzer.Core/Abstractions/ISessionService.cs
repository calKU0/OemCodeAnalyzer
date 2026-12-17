namespace OemCodeAnalyzer.Core.Abstractions;

/// <summary>Working session: XL login and the database connection based on it.</summary>
public interface ISessionService
{
    XlSessionInfo? Current { get; }

    Task<XlSessionInfo> StartAsync(CancellationToken cancellationToken = default);

    Task StopAsync();
}
