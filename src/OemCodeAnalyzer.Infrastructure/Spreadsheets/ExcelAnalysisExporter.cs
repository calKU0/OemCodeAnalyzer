using ClosedXML.Excel;
using OemCodeAnalyzer.Core.Abstractions;
using OemCodeAnalyzer.Core.Export;

namespace OemCodeAnalyzer.Infrastructure.Spreadsheets;

/// <summary>
/// Saves the analysis as an .xlsx file with ClosedXML (no Excel automation, no Excel installation required).
/// Prices and quantities are written as numbers, codes as text.
/// </summary>
internal sealed class ExcelAnalysisExporter : IAnalysisExporter
{
    private const string PriceFormat = "#,##0.00##";
    private const string QuantityFormat = "#,##0.##";

    private static readonly (string Header, Func<ExportRow, XLCellValue> Value, string? Format)[] Columns =
    [
        ("Status", r => r.Status, null),
        ("Kod", r => r.ProductCode, "@"),
        ("Nazwa towaru", r => r.ProductName, null),
        ("Kod dostawcy", r => r.SupplierCode, "@"),
        ("Dost. FZ/FAI/PW", r => r.LastSupplier, null),
        ("Stan", r => Number(r.Stock), QuantityFormat),
        ("Zam. ZZ", r => Number(r.Ordered), QuantityFormat),
        ("Cena", r => r.PurchasePrice.HasValue ? r.PurchasePrice.Value : r.PurchasePriceText, PriceFormat),
        ("Cena FZ/FAI/PW", r => Number(r.LastPurchasePrice), PriceFormat),
        ("Wal.", r => r.Currency, null),
        ("Połączone OEM", r => r.Oems, "@"),
        ("OEM [Wysz.]", r => r.OemSearches, "@"),
        ("Zast.", r => r.Application, null),
        ("Wysz.", r => r.Searches, "0"),
        ("Liczba kandydatów", r => r.CandidateCount, "0"),
        ("Twr_GIDNumer", r => r.ProductId.HasValue ? r.ProductId.Value : Blank.Value, "0"),
    ];

    public string FileFilter => "Skoroszyt programu Excel (*.xlsx)|*.xlsx";

    public string DefaultExtension => ".xlsx";

    public Task ExportAsync(string path, IReadOnlyList<ExportRow> rows, CancellationToken cancellationToken = default) =>
        Task.Run(() => Write(path, rows, cancellationToken), cancellationToken);

    private static void Write(string path, IReadOnlyList<ExportRow> rows, CancellationToken cancellationToken)
    {
        using var workbook = new XLWorkbook();
        var sheet = workbook.AddWorksheet("Analiza kodów");

        for (var c = 0; c < Columns.Length; c++)
        {
            sheet.Cell(1, c + 1).Value = Columns[c].Header;
        }

        for (var r = 0; r < rows.Count; r++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            for (var c = 0; c < Columns.Length; c++)
            {
                sheet.Cell(r + 2, c + 1).Value = Columns[c].Value(rows[r]);
            }
        }

        var lastRow = Math.Max(rows.Count + 1, 2);
        for (var c = 0; c < Columns.Length; c++)
        {
            if (Columns[c].Format is { } format)
            {
                sheet.Range(2, c + 1, lastRow, c + 1).Style.NumberFormat.Format = format;
            }
        }

        var table = sheet.Range(1, 1, lastRow, Columns.Length).CreateTable("Analiza");
        table.Theme = XLTableTheme.TableStyleLight9;
        sheet.SheetView.FreezeRows(1);
        sheet.Columns().AdjustToContents(1, Math.Min(lastRow, 500), 8d, 60d);

        workbook.SaveAs(path);
    }

    private static XLCellValue Number(decimal? value) => value.HasValue ? value.Value : Blank.Value;
}
