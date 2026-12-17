using System.Data;
using System.Runtime.InteropServices;
using Microsoft.Extensions.Logging;
using OemCodeAnalyzer.Core.Abstractions;

namespace OemCodeAnalyzer.Infrastructure.Sql;

/// <summary>
/// Reads product pictures from XL attachments (CDN.DaneBinarne). Attachments stored compressed
/// (DAB_Rozmiar &gt; 0) are decompressed with cdn_sys.dll from the XL installation.
/// Oversized attachments are skipped in SQL (<see cref="SqlQueries.ProductImages"/>), so a huge scan attached
/// to a card cannot exhaust the memory of the 32-bit process.
/// </summary>
internal sealed partial class ProductImageProvider(SqlConnectionFactory connections, ILogger<ProductImageProvider> logger)
    : IProductImageProvider
{
    private const int SmallBufferError = -5;

    public async Task<IReadOnlyList<byte[]>> GetImagesAsync(int productId, CancellationToken cancellationToken = default)
    {
        var images = new List<byte[]>();

        await using var connection = await connections.OpenAsync(cancellationToken).ConfigureAwait(false);
        await using var command = connections.CreateCommand(connection, SqlQueries.ProductImages);
        command.Parameters.Add("@id", SqlDbType.Int).Value = productId;

        await using var reader = await command.ExecuteReaderAsync(CommandBehavior.SequentialAccess, cancellationToken).ConfigureAwait(false);
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            if (reader.IsDBNull(0))
            {
                continue;
            }

            var data = (byte[])reader.GetValue(0);
            var uncompressedSize = reader.GetInt32(1);

            try
            {
                images.Add(uncompressedSize > 0 ? Decompress(data, uncompressedSize) : data);
            }
            catch (Exception ex) when (ex is InvalidOperationException or DllNotFoundException or EntryPointNotFoundException or OutOfMemoryException)
            {
                logger.LogWarning(ex, "Cannot decompress a picture of product {ProductId}", productId);
            }
        }

        return images;
    }

    private static byte[] Decompress(byte[] data, int uncompressedSize)
    {
        var destination = new byte[uncompressedSize];
        var destinationLength = uncompressedSize;
        var result = DecompressInMemory(destination, ref destinationLength, data, data.Length);

        return result switch
        {
            0 => destinationLength == destination.Length ? destination : destination[..destinationLength],
            SmallBufferError => throw new InvalidOperationException("cdn_sys: destination buffer too small."),
            _ => throw new InvalidOperationException($"cdn_sys: decompression failed ({result})."),
        };
    }

    [LibraryImport("cdn_sys.dll", EntryPoint = "DekompresujWPamieci_Raw")]
    private static partial int DecompressInMemory(byte[] destination, ref int destinationLength, byte[] source, int sourceLength);
}
