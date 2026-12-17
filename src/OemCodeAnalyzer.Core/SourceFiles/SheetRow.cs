namespace OemCodeAnalyzer.Core.SourceFiles;

/// <summary>Raw cell values of one spreadsheet row.</summary>
/// <param name="RowNumber">Row number in the spreadsheet (1-based).</param>
/// <param name="Cells">Values of the columns A, B, C, D… (null = empty cell).</param>
public sealed record SheetRow(int RowNumber, IReadOnlyList<object?> Cells);
