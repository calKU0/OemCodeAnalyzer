namespace OemCodeAnalyzer.Core.Domain;

/// <summary>XL product group (CDN.TwrGrupy, GIDTyp -16) with its full path.</summary>
public sealed record ProductGroup(int Id, string Path)
{
    public override string ToString() => Path;
}
