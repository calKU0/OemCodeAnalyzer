namespace OemCodeAnalyzer.Core.Domain;

/// <summary>Clicks of a product card on the B2B platform, grouped by day, customer, person and search phrase.</summary>
public sealed record ProductClick(DateTime? Date, string Customer, string Person, string Phrase, int Clicks);
