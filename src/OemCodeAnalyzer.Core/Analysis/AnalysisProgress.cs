namespace OemCodeAnalyzer.Core.Analysis;

/// <summary>Progress of the analysis; <paramref name="Total"/> is 0 when the stage has no measurable progress.</summary>
public sealed record AnalysisProgress(AnalysisStage Stage, int Done = 0, int Total = 0);
