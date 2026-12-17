namespace OemCodeAnalyzer.App.ViewModels;

/// <summary>State of the XL product of a grid row.</summary>
public enum RowState
{
    /// <summary>Exactly one product found - assigned automatically.</summary>
    Automatic,

    /// <summary>Product chosen by the user.</summary>
    Manual,

    /// <summary>Several products found - the user has to choose.</summary>
    Ambiguous,

    /// <summary>No product found for any OEM number of the supplier code.</summary>
    NotFound,
}
