using System.Text;
using System.Text.RegularExpressions;
using System.Web;

namespace VWare.Crawler.Service.Core.AI.Training.Reports;

/// <summary>
/// Canonicalizes URLs for consistent comparison.
/// Removes tracking parameters, normalizes case, removes fragments.
/// </summary>
public static partial class UrlCanonicalizer
{
    /// <summary>
    /// Query parameters to remove (tracking/marketing params).
    /// </summary>
    private static readonly HashSet<string> TrackingParams = new(StringComparer.OrdinalIgnoreCase)
    {
        // UTM parameters
        "utm_source", "utm_medium", "utm_campaign", "utm_term", "utm_content", "utm_id",
        // Common tracking
        "ref", "source", "campaign", "fbclid", "gclid", "msclkid",
        "mc_cid", "mc_eid", "affiliate", "partner",
        // Session/analytics
        "sessionid", "session_id", "_ga", "_gl",
        // Social
        "share", "shared", "from",
        // Misc
        "tracking", "tracker", "click_id", "clickid"
    };

    /// <summary>
    /// Canonicalizes a URL for comparison.
    /// </summary>
    /// <param name="url">The URL to canonicalize.</param>
    /// <returns>Canonical form of the URL, or empty string if invalid.</returns>
    public static string Canonicalize(string? url)
    {
        if (string.IsNullOrWhiteSpace(url))
            return string.Empty;

        url = url.Trim();

        // Try to parse the URL
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri))
        {
            // Try adding https:// prefix
            if (!url.StartsWith("http", StringComparison.OrdinalIgnoreCase))
            {
                url = "https://" + url;
                if (!Uri.TryCreate(url, UriKind.Absolute, out uri))
                    return url.ToLowerInvariant();
            }
            else
            {
                return url.ToLowerInvariant();
            }
        }

        var builder = new StringBuilder();

        // Normalize scheme to https (keep http for non-standard ports)
        var scheme = uri.Scheme.ToLowerInvariant();
        if (scheme == "http" && uri.Port == 80)
            scheme = "https";
        builder.Append(scheme);
        builder.Append("://");

        // Lowercase host
        builder.Append(uri.Host.ToLowerInvariant());

        // Include port only if non-standard
        if (!uri.IsDefaultPort)
        {
            builder.Append(':');
            builder.Append(uri.Port);
        }

        // Normalize path
        var path = uri.AbsolutePath;

        // Decode URL-encoded characters for comparison
        path = Uri.UnescapeDataString(path);

        // Remove trailing slash (unless root)
        if (path.Length > 1 && path.EndsWith('/'))
            path = path.TrimEnd('/');

        // Lowercase path
        builder.Append(path.ToLowerInvariant());

        // Process query string - remove tracking params
        if (!string.IsNullOrEmpty(uri.Query))
        {
            var query = uri.Query.TrimStart('?');
            var cleanParams = new List<(string Key, string Value)>();

            foreach (var param in query.Split('&', StringSplitOptions.RemoveEmptyEntries))
            {
                var parts = param.Split('=', 2);
                var key = parts[0];

                // Skip tracking parameters
                if (TrackingParams.Contains(key))
                    continue;

                // Skip parameters starting with utm_ or _ (common tracking prefixes)
                if (key.StartsWith("utm_", StringComparison.OrdinalIgnoreCase) ||
                    key.StartsWith("_", StringComparison.Ordinal))
                    continue;

                var value = parts.Length > 1 ? parts[1] : string.Empty;
                cleanParams.Add((key.ToLowerInvariant(), value));
            }

            // Sort parameters for deterministic ordering
            cleanParams.Sort((a, b) =>
            {
                var keyCompare = string.Compare(a.Key, b.Key, StringComparison.Ordinal);
                return keyCompare != 0 ? keyCompare : string.Compare(a.Value, b.Value, StringComparison.Ordinal);
            });

            if (cleanParams.Count > 0)
            {
                builder.Append('?');
                builder.Append(string.Join("&", cleanParams.Select(p =>
                    string.IsNullOrEmpty(p.Value) ? p.Key : $"{p.Key}={p.Value}")));
            }
        }

        // Fragment is intentionally excluded

        return builder.ToString();
    }

    /// <summary>
    /// Extracts the product slug from a supplier URL.
    /// </summary>
    public static string? ExtractSlug(string? url)
    {
        if (string.IsNullOrWhiteSpace(url))
            return null;

        var canonical = Canonicalize(url);

        // Extract last path segment as slug
        if (Uri.TryCreate(canonical, UriKind.Absolute, out var uri))
        {
            var path = uri.AbsolutePath.Trim('/');
            var segments = path.Split('/', StringSplitOptions.RemoveEmptyEntries);

            if (segments.Length > 0)
            {
                // Return last meaningful segment
                return segments[^1];
            }
        }

        return null;
    }

    /// <summary>
    /// Extracts the host from a URL.
    /// </summary>
    public static string? ExtractHost(string? url)
    {
        if (string.IsNullOrWhiteSpace(url))
            return null;

        if (Uri.TryCreate(url.Trim(), UriKind.Absolute, out var uri))
        {
            return uri.Host.ToLowerInvariant();
        }

        // Try with https prefix
        if (!url.StartsWith("http", StringComparison.OrdinalIgnoreCase))
        {
            if (Uri.TryCreate("https://" + url.Trim(), UriKind.Absolute, out uri))
            {
                return uri.Host.ToLowerInvariant();
            }
        }

        return null;
    }

    /// <summary>
    /// Compares two URLs for equality using canonical forms.
    /// </summary>
    public static bool AreEqual(string? url1, string? url2)
    {
        if (string.IsNullOrWhiteSpace(url1) && string.IsNullOrWhiteSpace(url2))
            return true;

        if (string.IsNullOrWhiteSpace(url1) || string.IsNullOrWhiteSpace(url2))
            return false;

        var canonical1 = Canonicalize(url1);
        var canonical2 = Canonicalize(url2);

        return string.Equals(canonical1, canonical2, StringComparison.Ordinal);
    }

    /// <summary>
    /// Checks if the predicted URL matches any of the ground truth URLs.
    /// </summary>
    public static bool MatchesAny(string? predicted, IEnumerable<string>? groundTruth)
    {
        if (string.IsNullOrWhiteSpace(predicted) || groundTruth == null)
            return false;

        var canonicalPredicted = Canonicalize(predicted);
        if (string.IsNullOrEmpty(canonicalPredicted))
            return false;

        foreach (var gt in groundTruth)
        {
            if (string.IsNullOrWhiteSpace(gt))
                continue;

            var canonicalGt = Canonicalize(gt);
            if (string.Equals(canonicalPredicted, canonicalGt, StringComparison.Ordinal))
                return true;
        }

        return false;
    }

    /// <summary>
    /// Checks if two URLs have the same slug (product identifier).
    /// </summary>
    public static bool SameSlugs(string? url1, string? url2)
    {
        var slug1 = ExtractSlug(url1);
        var slug2 = ExtractSlug(url2);

        if (string.IsNullOrEmpty(slug1) || string.IsNullOrEmpty(slug2))
            return false;

        return string.Equals(slug1, slug2, StringComparison.OrdinalIgnoreCase);
    }
}
