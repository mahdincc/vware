namespace VWare.Calculator.Service.Helper;

/// <summary>
/// Helper class for handling product status values.
/// </summary>
public static class StatusHelper
{
    /// <summary>
    /// Status values that indicate a product should be processed normally.
    /// </summary>
    private static readonly HashSet<string> ActiveStatuses = new(StringComparer.OrdinalIgnoreCase)
    {
        "ok"
    };

    /// <summary>
    /// Status values that indicate a product should be skipped from all VWare operations.
    /// These products are managed manually by the team and VWare should not reset stock or update them.
    /// Supported values: "s", "S", "ss", "SS"
    /// </summary>
    private static readonly HashSet<string> SkipStatuses = new(StringComparer.OrdinalIgnoreCase)
    {
        "s",
        "ss"
    };

    /// <summary>
    /// Checks if the given status indicates the product should be processed.
    /// </summary>
    /// <param name="status">The status value from the Google Sheet.</param>
    /// <returns>True if the product should be processed (status = "ok").</returns>
    public static bool IsActiveStatus(string? status)
    {
        if (string.IsNullOrWhiteSpace(status))
            return false;

        return ActiveStatuses.Contains(status.Trim());
    }

    /// <summary>
    /// Checks if the given status indicates the product should be skipped from all VWare operations.
    /// Skip status means: no stock reset, no price update, completely ignore.
    /// </summary>
    /// <param name="status">The status value from the Google Sheet.</param>
    /// <returns>True if the product should be skipped (status = "s", "S", "ss", "SS").</returns>
    public static bool IsSkipStatus(string? status)
    {
        if (string.IsNullOrWhiteSpace(status))
            return false;

        return SkipStatuses.Contains(status.Trim());
    }

    /// <summary>
    /// Gets the normalized status type for logging purposes.
    /// </summary>
    /// <param name="status">The raw status value.</param>
    /// <returns>A normalized status type string.</returns>
    public static string GetStatusType(string? status)
    {
        if (string.IsNullOrWhiteSpace(status))
            return "empty";

        var trimmed = status.Trim();

        if (IsActiveStatus(trimmed))
            return "active";

        if (IsSkipStatus(trimmed))
            return "skip";

        return "other";
    }
}
