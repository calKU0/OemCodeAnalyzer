using System.Data;
using System.Globalization;
using System.Text.Json;
using Microsoft.Data.SqlClient;
using OemCodeAnalyzer.Core.Abstractions;
using OemCodeAnalyzer.Core.Domain;
using OemCodeAnalyzer.Core.ProductCards;

namespace OemCodeAnalyzer.Infrastructure.Sql;

internal sealed class CatalogRepository(SqlConnectionFactory connections) : ICatalogRepository
{
    public async Task<IReadOnlyList<Contractor>> GetProducersAsync(CancellationToken cancellationToken = default)
    {
        await using var connection = await connections.OpenAsync(cancellationToken).ConfigureAwait(false);
        await using var command = connections.CreateCommand(connection, SqlQueries.Producers);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);

        var result = new List<Contractor>();
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            result.Add(ReadContractor(reader));
        }

        return result;
    }

    public async Task<Contractor?> GetContractorAsync(int contractorId, CancellationToken cancellationToken = default)
    {
        await using var connection = await connections.OpenAsync(cancellationToken).ConfigureAwait(false);
        await using var command = connections.CreateCommand(connection, SqlQueries.Contractor);
        command.Parameters.Add(new SqlParameter("@id", SqlDbType.Int) { Value = contractorId });
        await using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        return await reader.ReadAsync(cancellationToken).ConfigureAwait(false) ? ReadContractor(reader) : null;
    }

    public async Task<ProductGroup?> GetProductGroupAsync(int groupId, CancellationToken cancellationToken = default)
    {
        await using var connection = await connections.OpenAsync(cancellationToken).ConfigureAwait(false);
        await using var command = connections.CreateCommand(connection, SqlQueries.ProductGroup);
        command.Parameters.Add(new SqlParameter("@id", SqlDbType.Int) { Value = groupId });
        await using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        return await reader.ReadAsync(cancellationToken).ConfigureAwait(false)
            ? new ProductGroup(reader.GetInt32(0), Text(reader, 1))
            : null;
    }

    public async Task<int?> FindProductIdAsync(string code, CancellationToken cancellationToken = default)
    {
        await using var connection = await connections.OpenAsync(cancellationToken).ConfigureAwait(false);
        await using var command = connections.CreateCommand(connection, SqlQueries.ProductIdByCode);
        command.Parameters.Add(new SqlParameter("@code", SqlDbType.VarChar, 40) { Value = code });
        var value = await command.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false);
        return value is null or DBNull ? null : Convert.ToInt32(value, CultureInfo.InvariantCulture);
    }

    public async Task AddOemNumbersAsync(int productId, IReadOnlyCollection<NewOemNumber> oems, CancellationToken cancellationToken = default)
    {
        if (oems.Count == 0)
        {
            return;
        }

        var json = JsonSerializer.Serialize(oems.Select(o => new
        {
            code = o.Code,
            producerId = o.Producer?.Id,
            search = o.SearchInB2b ? 1 : 0,
            show = o.ShowInB2b ? 1 : 0,
        }));

        // One statement - either all numbers are saved or none.
        await using var connection = await connections.OpenAsync(cancellationToken).ConfigureAwait(false);
        await using var command = connections.CreateCommand(connection, SqlQueries.InsertOemNumbers);
        command.Parameters.Add(new SqlParameter("@productId", SqlDbType.Int) { Value = productId });
        command.Parameters.Add(new SqlParameter("@oems", SqlDbType.NVarChar, -1) { Value = json });
        await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
    }

    private static Contractor ReadContractor(SqlDataReader reader) =>
        new(reader.GetInt32(0), Text(reader, 1), Text(reader, 2));

    private static string Text(SqlDataReader reader, int ordinal) =>
        reader.IsDBNull(ordinal) ? string.Empty : Convert.ToString(reader.GetValue(ordinal), CultureInfo.InvariantCulture)!.Trim();
}
