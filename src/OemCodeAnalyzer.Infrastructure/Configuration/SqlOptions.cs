namespace OemCodeAnalyzer.Infrastructure.Configuration;

/// <summary>SQL Server settings (section "Sql" of appsettings.json).</summary>
public sealed class SqlOptions
{
    public const string SectionName = "Sql";

    /// <summary>Overrides the server returned by XL (optional).</summary>
    public string? Server { get; set; }

    /// <summary>Database name (optional). Must be the database XL is logged in to - a different one is rejected at start.</summary>
    public string? Database { get; set; }

    /// <summary>SQL login. When empty, Windows authentication is used.</summary>
    public string? UserId { get; set; }

    public string? Password { get; set; }

    public int CommandTimeoutSeconds { get; set; } = 120;

    /// <summary>
    /// Contractor of the in-house production: its internal receipts (PW) count as purchases of goods made in-house,
    /// which have no FZ/FAI invoices. Empty - only FZ/FAI are used.
    /// </summary>
    public string ProductionSupplier { get; set; } = "GĄSKA-PRODUKCJA";

    /// <summary>Database of the B2B platform with search and click statistics (on the same server).</summary>
    public string B2bDatabase { get; set; } = "nowe_b2b";
}
