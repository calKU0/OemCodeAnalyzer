using System.Collections.Concurrent;
using System.IO;
using System.Runtime;
using System.Windows.Media.Imaging;
using Microsoft.Extensions.Logging;
using OemCodeAnalyzer.Core.Abstractions;

namespace OemCodeAnalyzer.App.Services;

/// <summary>
/// Loads, decodes and caches product pictures. Shared by the product tooltip of the main grid and the product picker.
/// </summary>
/// <remarks>
/// The application is a 32-bit process (the XL API is 32-bit) with 2 GB of address space, a large part of which is
/// taken by XL itself and by the OEM index. Decoded pictures are large (width x height x 4 bytes), so:
/// <list type="bullet">
/// <item>pictures are decoded at most <see cref="MaxDecodeSize"/> pixels on the longer side (never upscaled),</item>
/// <item>the encoded file is not kept in memory (pixels are copied into a standalone frozen bitmap),</item>
/// <item>the cache is limited by the size of the decoded pixels and evicts the least recently used products,</item>
/// <item>when memory runs out anyway, the cache is emptied and the picture is reported as missing instead of crashing.</item>
/// </list>
/// </remarks>
public sealed class ProductImageCache(IProductImageProvider provider, ILogger<ProductImageCache> logger)
{
    /// <summary>The preview is at most ~600 px - 640 px keeps it sharp on high DPI screens.</summary>
    private const int MaxDecodeSize = 640;

    /// <summary>Maximum memory taken by decoded pictures (~40 pictures of 640x480).</summary>
    private const long MemoryBudgetBytes = 48L * 1024 * 1024;

    private readonly object _gate = new();
    private readonly Dictionary<int, LinkedListNode<CacheEntry>> _entries = [];
    private readonly LinkedList<CacheEntry> _recentlyUsed = new(); // most recently used first
    private readonly ConcurrentDictionary<int, Lazy<Task<IReadOnlyList<BitmapSource>>>> _loading = new();
    private long _cachedBytes;

    /// <summary>Returns the decoded pictures of the product (empty list when it has none or they cannot be loaded).</summary>
    public async Task<IReadOnlyList<BitmapSource>> GetAsync(int productId)
    {
        lock (_gate)
        {
            if (_entries.TryGetValue(productId, out var node))
            {
                _recentlyUsed.Remove(node);
                _recentlyUsed.AddFirst(node);
                return node.Value.Images;
            }
        }

        // One load per product even when the tooltip and the picker ask at the same time.
        var loading = _loading.GetOrAdd(productId, id => new Lazy<Task<IReadOnlyList<BitmapSource>>>(() => LoadAsync(id)));
        try
        {
            var images = await loading.Value.ConfigureAwait(false);
            Add(productId, images);
            return images;
        }
        finally
        {
            _loading.TryRemove(productId, out _);
        }
    }

    /// <summary>Drops all cached pictures (e.g. after the database was changed).</summary>
    public void Clear()
    {
        lock (_gate)
        {
            _entries.Clear();
            _recentlyUsed.Clear();
            _cachedBytes = 0;
        }
    }

    private async Task<IReadOnlyList<BitmapSource>> LoadAsync(int productId)
    {
        try
        {
            var data = await provider.GetImagesAsync(productId).ConfigureAwait(false);
            var images = new List<BitmapSource>(data.Count);
            foreach (var encoded in data)
            {
                if (Decode(encoded) is { } image)
                {
                    images.Add(image);
                }
            }

            return images;
        }
        catch (OutOfMemoryException ex)
        {
            ReleaseMemory(ex, productId);
            return [];
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Loading pictures of product {ProductId} failed", productId);
            return [];
        }
    }

    private void Add(int productId, IReadOnlyList<BitmapSource> images)
    {
        var size = images.Sum(SizeInBytes);

        lock (_gate)
        {
            if (_entries.ContainsKey(productId))
            {
                return;
            }

            _entries[productId] = _recentlyUsed.AddFirst(new CacheEntry(productId, images, size));
            _cachedBytes += size;

            // Evict the least recently used products, but always keep the one just added.
            while (_cachedBytes > MemoryBudgetBytes && _recentlyUsed.Count > 1)
            {
                var oldest = _recentlyUsed.Last!;
                _recentlyUsed.RemoveLast();
                _entries.Remove(oldest.Value.ProductId);
                _cachedBytes -= oldest.Value.SizeInBytes;
            }
        }
    }

    private BitmapSource? Decode(byte[] data)
    {
        try
        {
            using var stream = new MemoryStream(data, writable: false);

            // Read only the header to get the size, so small pictures are not upscaled and big ones are decoded small.
            var frame = BitmapDecoder.Create(stream, BitmapCreateOptions.DelayCreation, BitmapCacheOption.None).Frames[0];
            var (width, height) = (frame.PixelWidth, frame.PixelHeight);
            stream.Position = 0;

            var image = new BitmapImage();
            image.BeginInit();
            image.CacheOption = BitmapCacheOption.OnLoad;
            image.CreateOptions = BitmapCreateOptions.IgnoreColorProfile;
            image.StreamSource = stream;
            if (width >= height && width > MaxDecodeSize)
            {
                image.DecodePixelWidth = MaxDecodeSize;
            }
            else if (height > width && height > MaxDecodeSize)
            {
                image.DecodePixelHeight = MaxDecodeSize;
            }

            image.EndInit();

            // BitmapImage keeps a reference to its stream (the encoded file). Copying the pixels into a
            // standalone bitmap lets the encoded data be garbage collected.
            var pixels = new WriteableBitmap(image);
            pixels.Freeze(); // frozen bitmaps can be used on any thread
            return pixels;
        }
        catch (OutOfMemoryException ex)
        {
            ReleaseMemory(ex, null);
            return null;
        }
        catch (Exception ex) when (ex is NotSupportedException or FileFormatException or InvalidOperationException or ArgumentException
                                       or IOException or System.Runtime.InteropServices.COMException)
        {
            logger.LogWarning(ex, "Cannot decode a product picture ({Length} bytes)", data.Length);
            return null;
        }
    }

    /// <summary>Out of memory: drop the cached pictures and compact the heap, so the application keeps working.</summary>
    private void ReleaseMemory(OutOfMemoryException ex, int? productId)
    {
        logger.LogWarning(ex, "Out of memory while loading pictures of product {ProductId} - picture cache emptied", productId);
        Clear();
        GCSettings.LargeObjectHeapCompactionMode = GCLargeObjectHeapCompactionMode.CompactOnce;
        GC.Collect();
    }

    private static long SizeInBytes(BitmapSource image) =>
        (long)image.PixelWidth * image.PixelHeight * Math.Max(1, (image.Format.BitsPerPixel + 7) / 8);

    private sealed record CacheEntry(int ProductId, IReadOnlyList<BitmapSource> Images, long SizeInBytes);
}
