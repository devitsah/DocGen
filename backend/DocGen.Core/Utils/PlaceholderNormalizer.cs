namespace DocGen.Core.Utils;

/// <summary>
/// Normalises a string for placeholder matching.
/// Rule: remove every underscore, then uppercase everything.
///
/// Examples:
///   FullName      → FULLNAME
///   FULL_NAME     → FULLNAME
///   full_name     → FULLNAME
///   JoiningDate   → JOININGDATE
///   JOINING_DATE  → JOININGDATE
///   employeeId    → EMPLOYEEID
/// </summary>
public static class PlaceholderNormalizer
{
    public static string Normalize(string key) =>
        key.Replace("_", string.Empty).ToUpperInvariant();
}
