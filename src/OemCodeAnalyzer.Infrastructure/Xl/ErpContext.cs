namespace OemCodeAnalyzer.Infrastructure.Xl;

/// <summary>Values describing the XL company, resolved once after login.</summary>
internal sealed class ErpContext
{
    /// <summary>XL company id (GIDFirma) used when opening XL windows.</summary>
    public int CompanyId { get; set; }
}
