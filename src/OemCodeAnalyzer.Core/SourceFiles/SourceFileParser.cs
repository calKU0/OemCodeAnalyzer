using OemCodeAnalyzer.Core.Domain;
using OemCodeAnalyzer.Core.Text;

namespace OemCodeAnalyzer.Core.SourceFiles;

/// <summary>
/// Converts spreadsheet rows to <see cref="SourceRow"/>s.
/// </summary>
/// <remarks>
/// Like the previous version (which read Excel's UsedRange), the table may start anywhere in the sheet:
/// the header is the first row with at least two values (a title above it is skipped) and its first non-empty column
/// holds the supplier codes, followed by the OEM number, the purchase price and the application.
/// </remarks>
public static class SourceFileParser
{
    public const int SupplierCodeColumn = 0;
    public const int OemColumn = 1;
    public const int PriceColumn = 2;
    public const int ApplicationColumn = 3;

    /// <summary>
    /// Parses the rows. Empty rows are ignored. Rows without a supplier code or an OEM number are reported as incomplete
    /// (the previous version stopped reading at the first such row, or searched for an empty OEM which matched every product).
    /// </summary>
    public static SourceFile Parse(string path, IReadOnlyList<SheetRow> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);

        var result = new List<SourceRow>();
        var incomplete = new List<int>();

        var header = FindHeader(rows);
        var firstColumn = header < rows.Count ? FirstUsedColumn(rows[header]) : 0;

        for (var i = header + 1; i < rows.Count; i++)
        {
            var row = rows[i];
            var supplierCode = CellText.ToCode(Cell(row, firstColumn + SupplierCodeColumn));
            var oem = CellText.ToCode(Cell(row, firstColumn + OemColumn));
            var priceCell = Cell(row, firstColumn + PriceColumn);
            var priceText = CellText.ToText(priceCell);
            var application = CellText.ToText(Cell(row, firstColumn + ApplicationColumn));

            if (supplierCode.Length == 0 && oem.Length == 0)
            {
                if (priceText.Length > 0 || application.Length > 0)
                {
                    incomplete.Add(row.RowNumber);
                }

                continue;
            }

            if (supplierCode.Length == 0 || oem.Length == 0)
            {
                incomplete.Add(row.RowNumber);
                continue;
            }

            decimal? price = FlexibleDecimal.TryParse(priceCell, out var value) ? value : null;
            result.Add(new SourceRow(row.RowNumber, supplierCode, oem, price, priceText, application));
        }

        return new SourceFile(path, result, incomplete);
    }

    private static object? Cell(SheetRow row, int column) => column < row.Cells.Count ? row.Cells[column] : null;

    private static bool IsEmpty(object? value) => value is null || (value is string text && string.IsNullOrWhiteSpace(text));

    /// <summary>
    /// Index of the header: the first row with at least two values, so a title above the table ("Cennik 2026" in A1)
    /// is skipped; the first row with any value when there is no such row; rows.Count when the sheet is empty.
    /// </summary>
    private static int FindHeader(IReadOnlyList<SheetRow> rows)
    {
        var firstNonEmpty = rows.Count;
        for (var i = 0; i < rows.Count; i++)
        {
            var values = rows[i].Cells.Count(c => !IsEmpty(c));
            if (values >= 2)
            {
                return i;
            }

            if (values == 1 && firstNonEmpty == rows.Count)
            {
                firstNonEmpty = i;
            }
        }

        return firstNonEmpty;
    }

    /// <summary>Index of the leftmost column with a value in the header row (notes outside the table are ignored).</summary>
    private static int FirstUsedColumn(SheetRow header)
    {
        for (var column = 0; column < header.Cells.Count; column++)
        {
            if (!IsEmpty(header.Cells[column]))
            {
                return column;
            }
        }

        return 0;
    }
}
