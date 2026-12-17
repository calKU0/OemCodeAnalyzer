namespace OemCodeAnalyzer.Infrastructure.Configuration;

/// <summary>Comarch ERP XL settings (section "Xl" of appsettings.json).</summary>
public sealed class XlOptions
{
    public const string SectionName = "Xl";

    /// <summary>Program identifier shown in XL.</summary>
    public string ProgramId { get; set; } = "OemCodeAnalyzer";

    /// <summary>XL database (company). When empty, the XL login window lets the user choose it.</summary>
    public string? Database { get; set; }

    /// <summary>XL operator. Together with <see cref="Password"/> allows logging in without the XL login window.</summary>
    public string? Operator { get; set; }

    public string? Password { get; set; }
}
