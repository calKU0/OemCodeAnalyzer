using OemCodeAnalyzer.Core.Abstractions;
using OemCodeAnalyzer.Infrastructure.Configuration;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Options;

namespace OemCodeAnalyzer.Infrastructure.Sql;

/// <summary>
/// Creates connections to the XL database. The server and database are taken from the current
/// XL session (XLPolaczenie) unless overridden in the configuration, so the program always works on the database the operator logged in to.
/// </summary>
internal sealed class SqlConnectionFactory(IOptions<SqlOptions> options)
{
    private readonly SqlOptions _options = options.Value;
    private string? _connectionString;

    public int CommandTimeoutSeconds => _options.CommandTimeoutSeconds;

    public void Configure(XlSessionInfo session)
    {
        // The XL windows (product card, lists) and the SQL queries must use the same database - otherwise product ids
        // point to different products and new cards are created in one database but checked in another.
        if (!string.IsNullOrWhiteSpace(_options.Database) && !string.IsNullOrWhiteSpace(session.Database)
            && !string.Equals(_options.Database.Trim(), session.Database.Trim(), StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                $"Comarch ERP XL jest zalogowany do bazy {session.Database}, a w konfiguracji (Sql:Database) ustawiono bazę {_options.Database}. " +
                "Usuń Sql:Database z konfiguracji albo ustaw tę samą bazę co w Xl:Database.");
        }

        var builder = new SqlConnectionStringBuilder
        {
            DataSource = string.IsNullOrWhiteSpace(_options.Server) ? session.Server : _options.Server,
            InitialCatalog = string.IsNullOrWhiteSpace(_options.Database) ? session.Database : _options.Database,
            ApplicationName = "OemCodeAnalyzer",
            Encrypt = SqlConnectionEncryptOption.Optional,
            TrustServerCertificate = true,
            ConnectTimeout = 15,
        };

        if (string.IsNullOrWhiteSpace(_options.UserId))
        {
            builder.IntegratedSecurity = true;
        }
        else
        {
            builder.UserID = _options.UserId;
            builder.Password = _options.Password;
        }

        _connectionString = builder.ConnectionString;
    }

    public async Task<SqlConnection> OpenAsync(CancellationToken cancellationToken)
    {
        if (_connectionString is null)
        {
            throw new InvalidOperationException("Database connection is not configured - the XL session has not been started.");
        }

        var connection = new SqlConnection(_connectionString);
        try
        {
            await connection.OpenAsync(cancellationToken).ConfigureAwait(false);
            return connection;
        }
        catch
        {
            await connection.DisposeAsync().ConfigureAwait(false);
            throw;
        }
    }

    public SqlCommand CreateCommand(SqlConnection connection, string sql)
    {
        var command = connection.CreateCommand();
        command.CommandText = sql;
        command.CommandTimeout = _options.CommandTimeoutSeconds;
        return command;
    }
}
