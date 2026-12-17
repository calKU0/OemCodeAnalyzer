namespace OemCodeAnalyzer.Core.Abstractions;

/// <summary>Product pictures stored in XL attachments.</summary>
public interface IProductImageProvider
{
    /// <summary>Returns the encoded (png/jpg/bmp) pictures attached to the product card.</summary>
    Task<IReadOnlyList<byte[]>> GetImagesAsync(int productId, CancellationToken cancellationToken = default);
}
