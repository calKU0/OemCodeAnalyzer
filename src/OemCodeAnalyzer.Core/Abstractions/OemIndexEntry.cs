namespace OemCodeAnalyzer.Core.Abstractions;

/// <summary>Searchable text of a product: its OEM numbers (CDN.OEM contains also the code and the name).</summary>
public sealed record OemIndexEntry(int ProductId, string Text);
