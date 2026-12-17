namespace OemCodeAnalyzer.App.ViewModels;

/// <summary>Dismissible message shown above the grid.</summary>
public sealed record Notification(NotificationSeverity Severity, string Message);
