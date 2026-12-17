using System.Globalization;
using Microsoft.Extensions.Logging;
using OemCodeAnalyzer.Core.Abstractions;
using OemCodeAnalyzer.Infrastructure.Sql;

namespace OemCodeAnalyzer.Infrastructure.Xl;

/// <summary>
/// Starts the working session: logs in to XL, configures the database connection using the
/// parameters of the XL session and resolves company-wide values.
/// </summary>
internal sealed class ErpSessionService(
    IXlClient xl,
    SqlConnectionFactory connections,
    ErpContext context,
    ILogger<ErpSessionService> logger) : ISessionService
{
    public XlSessionInfo? Current { get; private set; }

    public async Task<XlSessionInfo> StartAsync(CancellationToken cancellationToken = default)
    {
        var session = await xl.LoginAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            connections.Configure(session);

            await using var connection = await connections.OpenAsync(cancellationToken).ConfigureAwait(false);
            await using var command = connections.CreateCommand(connection, SqlQueries.CompanyId);
            var companyId = await command.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false);
            context.CompanyId = Convert.ToInt32(companyId ?? 0, CultureInfo.InvariantCulture);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Cannot connect to the XL database {Database} on {Server}", session.Database, session.Server);
            await xl.LogoutAsync().ConfigureAwait(false);
            throw;
        }

        Current = session;
        return session;
    }

    public async Task StopAsync()
    {
        if (Current is null)
        {
            return;
        }

        await xl.LogoutAsync().ConfigureAwait(false);
        Current = null;
    }
}
