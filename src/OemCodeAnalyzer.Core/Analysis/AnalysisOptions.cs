namespace OemCodeAnalyzer.Core.Analysis;

/// <summary>Analysis settings (section "Analysis" of appsettings.json).</summary>
public sealed class AnalysisOptions
{
    public const string SectionName = "Analysis";

    /// <summary>B2B searches of an OEM number are counted from this many days back (default 2 years).</summary>
    public int SearchHistoryDays { get; set; } = 730;

    /// <summary>Clicks of a product card are shown from this many days back.</summary>
    public int ClickHistoryDays { get; set; } = 360;

    /// <summary>Maximum number of products returned for one OEM number (very short numbers match thousands).</summary>
    public int MaxCandidatesPerOem { get; set; } = 300;

    /// <summary>The in-memory OEM index is reloaded from the database when it is older than this.</summary>
    public TimeSpan IndexMaxAge { get; set; } = TimeSpan.FromMinutes(15);
}
