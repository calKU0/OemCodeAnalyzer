using OemCodeAnalyzer.Core.Domain;

namespace OemCodeAnalyzer.Core.Abstractions;

/// <summary>Reads the spreadsheet with supplier codes.</summary>
public interface ISourceFileReader
{
    /// <summary>Filter for the "open file" dialog.</summary>
    string FileFilter { get; }

    /// <summary>Returns true for file types that can be read (used by drag and drop).</summary>
    bool CanRead(string path);

    Task<SourceFile> ReadAsync(string path, CancellationToken cancellationToken = default);
}
