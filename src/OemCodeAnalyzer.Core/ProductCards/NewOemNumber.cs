using OemCodeAnalyzer.Core.Domain;

namespace OemCodeAnalyzer.Core.ProductCards;

/// <summary>OEM number saved in dbo.TwrKodyOEM for a new product.</summary>
/// <param name="Code">OEM number.</param>
/// <param name="Producer">Producer (contractor with the "Producent" attribute), optional.</param>
/// <param name="SearchInB2b">The product is found on the B2B platform by this number (TKO_SzukajB2B).</param>
/// <param name="ShowInB2b">The number is shown on the B2B platform (TKO_PokazB2B).</param>
public sealed record NewOemNumber(string Code, Contractor? Producer, bool SearchInB2b, bool ShowInB2b);
