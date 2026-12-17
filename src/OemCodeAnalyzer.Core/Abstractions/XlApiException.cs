namespace OemCodeAnalyzer.Core.Abstractions;

/// <summary>Error reported by the Comarch ERP XL API. The message is meant for the user.</summary>
public sealed class XlApiException(string message, int errorCode = 0) : Exception(message)
{
    public int ErrorCode { get; } = errorCode;
}
