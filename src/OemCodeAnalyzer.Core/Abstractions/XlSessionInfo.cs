namespace OemCodeAnalyzer.Core.Abstractions;

/// <summary>Logged-in XL session and the database it works on.</summary>
public sealed record XlSessionInfo(int SessionId, string Operator, string Server, string Database);
