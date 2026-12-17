namespace OemCodeAnalyzer.Core.Domain;

/// <summary>XL contractor (CDN.KntKarty) - a supplier or an OEM producer.</summary>
public sealed record Contractor(int Id, string Acronym, string Name)
{
    public override string ToString() => Name.Length > 0 && !Name.Equals(Acronym, StringComparison.OrdinalIgnoreCase) ? $"{Acronym}  ({Name})" : Acronym;
}
