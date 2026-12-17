namespace OemCodeAnalyzer.Core.Domain;

/// <summary>Rows read from a spreadsheet.</summary>
/// <param name="Path">Full path of the file.</param>
/// <param name="Rows">Complete rows (supplier code and OEM number filled).</param>
/// <param name="IncompleteRows">Numbers of rows skipped because the supplier code or the OEM number was missing.</param>
public sealed record SourceFile(string Path, IReadOnlyList<SourceRow> Rows, IReadOnlyList<int> IncompleteRows)
{
    public string FileName => System.IO.Path.GetFileName(Path);
}
