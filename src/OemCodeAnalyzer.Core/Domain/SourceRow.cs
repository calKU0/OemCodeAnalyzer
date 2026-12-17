namespace OemCodeAnalyzer.Core.Domain;

/// <summary>One row of the analysed spreadsheet.</summary>
/// <param name="RowNumber">Row number in the spreadsheet (1 = header).</param>
/// <param name="SupplierCode">Column A - supplier's product code.</param>
/// <param name="OemCode">Column B - OEM number.</param>
/// <param name="PurchasePrice">Column C - purchase price offered by the supplier, when it is a number.</param>
/// <param name="PurchasePriceText">Column C as written in the file (shown when it is not a number).</param>
/// <param name="Application">Column D - application (machine, model).</param>
public sealed record SourceRow(
    int RowNumber,
    string SupplierCode,
    string OemCode,
    decimal? PurchasePrice,
    string PurchasePriceText,
    string Application);
