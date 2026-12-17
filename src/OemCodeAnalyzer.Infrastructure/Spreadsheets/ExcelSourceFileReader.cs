using System.IO;
using System.Text;
using ExcelDataReader;
using OemCodeAnalyzer.Core.Abstractions;
using OemCodeAnalyzer.Core.Domain;
using OemCodeAnalyzer.Core.SourceFiles;

namespace OemCodeAnalyzer.Infrastructure.Spreadsheets;

/// <summary>
/// Reads the source spreadsheet with ExcelDataReader - a streaming reader that does not need Excel installed.
/// The previous version automated Excel through COM and read every cell separately (very slow); it also read
/// the formula text instead of the value of calculated cells.
/// Only the first worksheet is read; the header and the first column are found by <see cref="SourceFileParser"/>.
/// </summary>
internal sealed class ExcelSourceFileReader : ISourceFileReader
{
    private static readonly string[] Extensions = [".xlsx", ".xlsm", ".xls", ".xlsb", ".csv"];

    static ExcelSourceFileReader()
    {
        // Legacy .xls and .csv files may use code pages that are not available in .NET by default.
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
    }

    public string FileFilter => "Arkusze Excel (*.xlsx;*.xlsm;*.xls;*.xlsb;*.csv)|*.xlsx;*.xlsm;*.xls;*.xlsb;*.csv|Wszystkie pliki (*.*)|*.*";

    public bool CanRead(string path) => Extensions.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase);

    public Task<SourceFile> ReadAsync(string path, CancellationToken cancellationToken = default) =>
        Task.Run(() => SourceFileParser.Parse(path, ReadRows(path, cancellationToken)), cancellationToken);

    private static List<SheetRow> ReadRows(string path, CancellationToken cancellationToken)
    {
        // FileShare.ReadWrite allows reading a file that is currently open in Excel.
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        using var reader = Path.GetExtension(path).Equals(".csv", StringComparison.OrdinalIgnoreCase)
            // CSV files saved by a Polish Excel are in Windows-1250; UTF-8 files (with BOM) are still detected.
            ? ExcelReaderFactory.CreateCsvReader(stream, new ExcelReaderConfiguration { FallbackEncoding = Encoding.GetEncoding(1250) })
            : ExcelReaderFactory.CreateReader(stream);

        var rows = new List<SheetRow>();
        var rowNumber = 0;

        while (reader.Read())
        {
            cancellationToken.ThrowIfCancellationRequested();
            rowNumber++;

            var cells = new object?[reader.FieldCount];
            for (var column = 0; column < cells.Length; column++)
            {
                cells[column] = reader.GetValue(column);
            }

            rows.Add(new SheetRow(rowNumber, cells));
        }

        return rows;
    }
}
