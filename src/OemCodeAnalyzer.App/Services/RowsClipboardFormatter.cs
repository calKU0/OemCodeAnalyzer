using System.Globalization;
using System.Text;
using OemCodeAnalyzer.App.ViewModels;

namespace OemCodeAnalyzer.App.Services;

/// <summary>Formats grid rows as tab separated text with a header row - pastes into Excel as a table.</summary>
public static class RowsClipboardFormatter
{
    private static readonly string[] Headers =
    [
        "Kod", "Nazwa towaru", "Kod dostawcy", "Dost. FZ/FAI/PW", "Stan", "Zam. ZZ", "Cena", "Cena FZ/FAI/PW", "Wal.", "Połączone OEM", "Zast.", "Wysz.",
    ];

    public static string Format(IEnumerable<CodeRowViewModel> rows, CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(rows);

        var builder = new StringBuilder();
        builder.AppendJoin('\t', Headers).AppendLine();

        foreach (var row in rows)
        {
            builder.AppendJoin('\t',
                Clean(row.Product?.Code),
                Clean(row.ProductName),
                Clean(row.Group.SupplierCode),
                Clean(row.LastSupplier),
                row.Stock?.ToString(Formats.Quantity, culture) ?? string.Empty,
                row.OrderedQuantity?.ToString(Formats.Quantity, culture) ?? string.Empty,
                Clean(row.PurchasePriceText),
                row.LastPurchasePrice?.ToString(Formats.Price, culture) ?? string.Empty,
                Clean(row.Currency),
                Clean(row.OemsText),
                Clean(row.ApplicationText),
                row.Searches.ToString(culture)).AppendLine();
        }

        return builder.ToString();
    }

    /// <summary>Tabs and line breaks would break the table structure.</summary>
    private static string Clean(string? value) =>
        value is null ? string.Empty : value.Replace('\t', ' ').Replace('\r', ' ').Replace('\n', ' ');
}
