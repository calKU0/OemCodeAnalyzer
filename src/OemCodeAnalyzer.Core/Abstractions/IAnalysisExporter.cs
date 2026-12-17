using OemCodeAnalyzer.Core.Export;

namespace OemCodeAnalyzer.Core.Abstractions;

/// <summary>Saves the analysis as a spreadsheet.</summary>
public interface IAnalysisExporter
{
    /// <summary>Filter for the "save file" dialog.</summary>
    string FileFilter { get; }

    string DefaultExtension { get; }

    Task ExportAsync(string path, IReadOnlyList<ExportRow> rows, CancellationToken cancellationToken = default);
}
