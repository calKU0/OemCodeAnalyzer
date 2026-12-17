using System.Data;
using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Options;
using OemCodeAnalyzer.Core.Abstractions;
using OemCodeAnalyzer.Core.Domain;
using OemCodeAnalyzer.Infrastructure.Configuration;

namespace OemCodeAnalyzer.Infrastructure.Sql;

internal sealed partial class ProductRepository : IProductRepository
{
    /// <summary>Number of ids/codes sent in one query - keeps the JSON parameter and the plan reasonably small.</summary>
    private const int BatchSize = 1000;

    private readonly SqlConnectionFactory _connections;
    private readonly string _searchCountsSql;
    private readonly string _productClicksSql;
    private readonly string _productionSupplier;

    public ProductRepository(SqlConnectionFactory connections, IOptions<SqlOptions> options)
    {
        _connections = connections;
        _productionSupplier = options.Value.ProductionSupplier?.Trim() ?? string.Empty;
        var b2b = QuoteDatabaseName(options.Value.B2bDatabase);
        _searchCountsSql = SqlQueries.SearchCounts.Replace(SqlQueries.B2bDatabasePlaceholder, b2b, StringComparison.Ordinal);
        _productClicksSql = SqlQueries.ProductClicks.Replace(SqlQueries.B2bDatabasePlaceholder, b2b, StringComparison.Ordinal);
    }

    public async Task<IReadOnlyList<OemIndexEntry>> LoadIndexEntriesAsync(CancellationToken cancellationToken = default)
    {
        await using var connection = await _connections.OpenAsync(cancellationToken).ConfigureAwait(false);
        await using var command = _connections.CreateCommand(connection, SqlQueries.OemIndexEntries);
        await using var reader = await command.ExecuteReaderAsync(CommandBehavior.SequentialAccess, cancellationToken).ConfigureAwait(false);

        var entries = new List<OemIndexEntry>(capacity: 300_000);
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            entries.Add(new OemIndexEntry(reader.GetInt32(0), reader.GetString(1)));
        }

        return entries;
    }

    public async Task<IReadOnlyDictionary<int, ProductInfo>> GetProductsAsync(
        IReadOnlyCollection<int> productIds,
        CancellationToken cancellationToken = default)
    {
        var result = new Dictionary<int, ProductInfo>();
        if (productIds.Count == 0)
        {
            return result;
        }

        await using var connection = await _connections.OpenAsync(cancellationToken).ConfigureAwait(false);
        foreach (var batch in productIds.Distinct().Chunk(BatchSize))
        {
            await using var command = _connections.CreateCommand(connection, SqlQueries.ProductDetails);
            command.Parameters.Add(JsonParameter("@ids", batch));
            command.Parameters.Add(new SqlParameter("@productionSupplier", SqlDbType.VarChar, 20) { Value = _productionSupplier });

            await using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
            while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
            {
                var product = ReadProduct(reader);
                result[product.Id] = product;
            }
        }

        return result;
    }

    public async Task<IReadOnlyDictionary<string, int>> GetSearchCountsAsync(
        IReadOnlyCollection<string> oemCodes,
        DateTime since,
        CancellationToken cancellationToken = default)
    {
        var result = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var codes = oemCodes.Where(c => !string.IsNullOrWhiteSpace(c)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (codes.Count == 0)
        {
            return result;
        }

        await using var connection = await _connections.OpenAsync(cancellationToken).ConfigureAwait(false);
        foreach (var batch in codes.Chunk(BatchSize))
        {
            await using var command = _connections.CreateCommand(connection, _searchCountsSql);
            command.Parameters.Add(JsonParameter("@codes", batch));
            command.Parameters.Add(new SqlParameter("@from", SqlDbType.DateTime) { Value = since.Date });
            command.Parameters.Add(new SqlParameter("@to", SqlDbType.DateTime) { Value = DateTime.Today.AddDays(1) });

            await using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
            while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
            {
                var code = reader.GetString(0);
                result[code] = result.GetValueOrDefault(code) + reader.GetInt32(1);
            }
        }

        return result;
    }

    public async Task<IReadOnlyList<ProductClick>> GetProductClicksAsync(
        int productId,
        DateTime since,
        CancellationToken cancellationToken = default)
    {
        await using var connection = await _connections.OpenAsync(cancellationToken).ConfigureAwait(false);
        await using var command = _connections.CreateCommand(connection, _productClicksSql);
        command.Parameters.Add(new SqlParameter("@id", SqlDbType.Int) { Value = productId });
        command.Parameters.Add(new SqlParameter("@from", SqlDbType.DateTime) { Value = since });

        await using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        var clicks = new List<ProductClick>();
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            clicks.Add(new ProductClick(
                reader.IsDBNull(0) ? null : Convert.ToDateTime(reader.GetValue(0), CultureInfo.InvariantCulture),
                Text(reader, 1),
                Text(reader, 2),
                Text(reader, 3),
                reader.GetInt32(4)));
        }

        return clicks;
    }

    private static ProductInfo ReadProduct(SqlDataReader reader)
    {
        var priceOrdinal = reader.GetOrdinal("Price");
        return new ProductInfo
        {
            Id = reader.GetInt32(reader.GetOrdinal("Twr_GIDNumer")),
            Code = Text(reader, reader.GetOrdinal("Twr_Kod")),
            Name = Text(reader, reader.GetOrdinal("Twr_Nazwa")),
            Stock = reader.GetDecimal(reader.GetOrdinal("Stock")),
            LastPurchasePrice = reader.IsDBNull(priceOrdinal) ? null : reader.GetDecimal(priceOrdinal),
            Currency = Text(reader, reader.GetOrdinal("Currency")),
            LastSupplier = Text(reader, reader.GetOrdinal("Supplier")),
            OrderedQuantity = reader.GetDecimal(reader.GetOrdinal("Ordered")),
            OrderedDocuments = Text(reader, reader.GetOrdinal("OrderedDocuments")),
        };
    }

    private static string Text(SqlDataReader reader, int ordinal) =>
        reader.IsDBNull(ordinal) ? string.Empty : Convert.ToString(reader.GetValue(ordinal), CultureInfo.InvariantCulture)!.Trim();

    internal static SqlParameter JsonParameter<T>(string name, IEnumerable<T> values) =>
        new(name, SqlDbType.NVarChar, -1) { Value = JsonSerializer.Serialize(values) };

    /// <summary>The database name comes from the configuration; only plain identifiers are accepted.</summary>
    internal static string QuoteDatabaseName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name) || !DatabaseNamePattern().IsMatch(name))
        {
            throw new InvalidOperationException($"Nieprawidłowa nazwa bazy B2B w konfiguracji (Sql:B2bDatabase): '{name}'.");
        }

        return $"[{name}]";
    }

    [GeneratedRegex("^[A-Za-z0-9_]+$")]
    private static partial Regex DatabaseNamePattern();
}
