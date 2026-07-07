using System.Text.RegularExpressions;

namespace VWare.Diagnostics.Redaction;

/// <summary>
/// Centralized engine for redacting sensitive information from diagnostic outputs.
/// Used by all VWare tools to ensure consistent secret handling.
/// </summary>
public static class RedactionEngine
{
    private static readonly Regex BearerTokenPattern = new(
        @"Bearer\s+[A-Za-z0-9\-_\.]+",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex AuthorizationPattern = new(
        @"Authorization[:\s]+[^\s\]]+",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex TokenPattern = new(
        @"token[=:\s]+[A-Za-z0-9\-_\.]{20,}",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex ApiKeyPattern = new(
        @"api[_-]?key[=:\s]+[A-Za-z0-9\-_\.]{10,}",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex SnappShopTokenPattern = new(
        @"SNAPPSHOP_TOKEN[=:\s]+[^\s]+",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex PasswordPattern = new(
        @"password[=:\s]+[^\s;]+",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex ConnectionStringPasswordPattern = new(
        @"Password=[^;]+",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex JwtPattern = new(
        @"eyJ[A-Za-z0-9\-_]+\.eyJ[A-Za-z0-9\-_]+\.[A-Za-z0-9\-_]+",
        RegexOptions.Compiled);

    /// <summary>
    /// Redacts secrets from arbitrary text (logs, error messages, etc.).
    /// </summary>
    public static string RedactSecrets(string? text)
    {
        if (string.IsNullOrEmpty(text)) return text ?? string.Empty;

        text = BearerTokenPattern.Replace(text, "Bearer [REDACTED]");
        text = AuthorizationPattern.Replace(text, "Authorization: [REDACTED]");
        text = TokenPattern.Replace(text, "token=[REDACTED]");
        text = ApiKeyPattern.Replace(text, "api_key=[REDACTED]");
        text = SnappShopTokenPattern.Replace(text, "SNAPPSHOP_TOKEN=[REDACTED]");
        text = PasswordPattern.Replace(text, "password=[REDACTED]");
        text = ConnectionStringPasswordPattern.Replace(text, "Password=[REDACTED]");
        text = JwtPattern.Replace(text, "[JWT_REDACTED]");

        return text;
    }

    /// <summary>
    /// Redacts user profile paths to prevent revealing usernames.
    /// </summary>
    public static string RedactPath(string? path)
    {
        if (string.IsNullOrEmpty(path)) return path ?? string.Empty;

        var userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        if (!string.IsNullOrEmpty(userProfile) && path.StartsWith(userProfile, StringComparison.OrdinalIgnoreCase))
        {
            return path.Replace(userProfile, "[USER_HOME]");
        }

        // Also handle Windows-style paths like C:\Users\username
        var match = Regex.Match(path, @"^[A-Za-z]:\\Users\\[^\\]+", RegexOptions.IgnoreCase);
        if (match.Success)
        {
            return Regex.Replace(path, @"^[A-Za-z]:\\Users\\[^\\]+", "[USER_HOME]", RegexOptions.IgnoreCase);
        }

        return path;
    }

    /// <summary>
    /// Redacts URL query strings which may contain tokens/keys.
    /// Preserves scheme, host, and path.
    /// </summary>
    public static string RedactUrl(string? url)
    {
        if (string.IsNullOrEmpty(url)) return "[empty]";

        try
        {
            var uri = new Uri(url);
            // Keep scheme + host + path, remove query string
            return $"{uri.Scheme}://{uri.Host}{uri.AbsolutePath}";
        }
        catch
        {
            return "[invalid-url]";
        }
    }

    /// <summary>
    /// Checks if a string potentially contains secrets (for validation/testing).
    /// </summary>
    public static bool ContainsPotentialSecrets(string? text)
    {
        if (string.IsNullOrEmpty(text)) return false;

        return BearerTokenPattern.IsMatch(text) ||
               AuthorizationPattern.IsMatch(text) ||
               TokenPattern.IsMatch(text) ||
               ApiKeyPattern.IsMatch(text) ||
               SnappShopTokenPattern.IsMatch(text) ||
               PasswordPattern.IsMatch(text) ||
               JwtPattern.IsMatch(text);
    }
}
