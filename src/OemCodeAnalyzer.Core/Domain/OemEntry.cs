namespace OemCodeAnalyzer.Core.Domain;

/// <summary>OEM number of a supplier code with its B2B statistics.</summary>
/// <param name="Code">OEM number.</param>
/// <param name="Application">Application from the file (joined when the OEM was given in several rows).</param>
/// <param name="Searches">Number of distinct B2B customers who searched for this exact OEM in the last 2 years.</param>
/// <param name="MatchedProducts">Number of XL products whose code, name or OEM numbers contain this OEM.</param>
/// <param name="IsTruncated">True when more products matched than the limit (Analysis:MaxCandidatesPerOem) - the list is incomplete.</param>
public sealed record OemEntry(string Code, string Application, int Searches, int MatchedProducts, bool IsTruncated = false);
