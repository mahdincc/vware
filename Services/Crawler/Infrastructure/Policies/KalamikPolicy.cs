using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Crawler.Models.Shops;
using Serilog;

namespace Crawler.Infrastructure.Policies;

internal enum KalamikRequestIntent
{
    HtmlDocument,
    ImageAsset
}

internal enum CaptchaSeverity
{
    Soft,
    Hard
}

internal readonly record struct CaptchaDetectionResult(bool IsCaptcha, string? Reason, string? Indicator, CaptchaSeverity Severity)
{
    public static CaptchaDetectionResult None => new(false, null, null, CaptchaSeverity.Soft);
}

internal readonly record struct PolicyWaitResult(
    bool CanProceed,
    DateTimeOffset NextAllowedAt,
    TimeSpan Delay,
    DateTimeOffset? CircuitUntil,
    string? Reason)
{
    public static PolicyWaitResult Allow(DateTimeOffset nextAllowedAt, TimeSpan delay) =>
        new(true, nextAllowedAt, delay, null, null);

    public static PolicyWaitResult CircuitOpen(DateTimeOffset until, string? reason) =>
        new(false, until, TimeSpan.Zero, until, reason ?? "Circuit open");
}

public readonly record struct PolicySnapshot(
    int Attempted,
    int Success,
    int Skipped,
    int Retries,
    int CaptchaHits,
    int CircuitTrips,
    DateTimeOffset? NextAllowedAt,
    string? CircuitReason,
    DateTimeOffset? CircuitOpenUntil);

public enum KalamikCircuitState
{
    Closed,
    HalfOpen,
    Open
}

public readonly record struct KalamikHostStateSnapshot(
    KalamikCircuitState State,
    DateTimeOffset NextAllowedAt,
    DateTimeOffset? CircuitUntil,
    TimeSpan? RemainingPause,
    string? CircuitReason,
    double CurrentBackoffMs,
    int Inflight,
    int ConsecutiveCaptchas,
    int CaptchaTierLevel);

internal sealed class KalamikPolicy
{
    public static KalamikPolicy Shared { get; } = new();

    internal const int MaxTransientRetries = 3;
    internal const int MaxProductAttempts = 2;

    private const double DefaultMinDelayMs = 8_000d;
    private const double DefaultMaxDelayMs = 12_000d;
    private const double DefaultJitterMinMs = 2_000d;
    private const double DefaultJitterMaxMs = 4_000d;
    private const int MaxRequestsPerMinute = 6;
    private const int MaxRequestsPerHour = 120;
    private const int BatchSize = 10;
    private const int BatchPauseMs = 90_000;
    private const int FailureThreshold = 2;
    private const double BackoffBaseDelayMs = 2_000d;
    private const double BackoffMultiplier = 2.5d;
    private const double BackoffMaxMs = 10_000d;
    private static readonly TimeSpan CircuitCooldown = TimeSpan.FromHours(6);
    private static readonly TimeSpan CaptchaTierResetWindow = TimeSpan.FromMinutes(30);
    private static readonly TimeSpan TierOnePause = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan TierTwoPause = TimeSpan.FromMinutes(30);
    private static readonly TimeSpan TierThreeMinPause = TimeSpan.FromHours(2);
    private static readonly TimeSpan TierThreeMaxPause = TimeSpan.FromHours(6);
    private static readonly TimeSpan OneMinute = TimeSpan.FromMinutes(1);
    private static readonly TimeSpan OneHour = TimeSpan.FromHours(1);

    // Session refresh triggers - when these happen, cookies should be cleared
    private static bool _sessionRefreshRequired;
    private static readonly object _sessionRefreshLock = new();

    private static readonly HashSet<HttpStatusCode> RetryableStatusCodes = new(new[]
    {
        HttpStatusCode.TooManyRequests,
        HttpStatusCode.InternalServerError,
        HttpStatusCode.BadGateway,
        HttpStatusCode.ServiceUnavailable,
        HttpStatusCode.GatewayTimeout
    });

    private static readonly string[] ProductPaths =
    {
        "/fa/product/"
    };

    private static readonly string[] ListPaths =
    {
        "/fa/category/"
    };

    private static readonly string[] ExcludePaths =
    {
        "/cap.php",
        "/robots.txt",
        "/admin",
        "/login",
        "/account",
        "/user",
        "/search",
        "/cart",
        "/checkout"
    };

    private static readonly string[] NoiseQueryKeys =
    {
        "sort",
        "filter",
        "filtering",
        "page",
        "page_size",
        "pagesize",
        "pageSize",
        "pages",
        "pagecount",
        "pagescount",
        "p",
        "view",
        "viewmode",
        "viewMode",
        "order",
        "orderby",
        "direction",
        "dir",
        "layout",
        "display",
        "attribute"
    };

    private static readonly string[] TrackingPrefixes =
    {
        "utm_",
        "mc_",
        "icid_"
    };

    private static readonly string[] TrackingKeys =
    {
        "fbclid",
        "gclid",
        "yclid"
    };

    private static readonly string[] ImageContentTypes =
    {
        "image/png",
        "image/jpeg",
        "image/webp"
    };

    private static readonly string[] HtmlCaptchaIndicators =
    {
        "src=\"/cap.php\"",
        "action=\"/cap.php\"",
        "name=\"captcha\"",
        "کد امنیتی",
        "عبارت امنیتی"
    };

    // Google reCAPTCHA indicators - treated as Hard CAPTCHA (requires human intervention)
    private static readonly string[] GoogleRecaptchaIndicators =
    {
        "class=\"g-recaptcha\"",
        "data-sitekey=",
        "grecaptcha.execute",
        "recaptcha/api.js",
        "recaptcha/api2/anchor",
        "recaptcha/enterprise.js",
        "<iframe[^>]*recaptcha"
    };

    // Soft indicators that suggest CAPTCHA might be present but page may still be usable
    private static readonly string[] SoftCaptchaHints =
    {
        "لطفا کد امنیتی",
        "تایید امنیتی",
        "robot نیستم"
    };

    private readonly Uri _baseUri = new("https://www.kalamik.com/");
    private readonly object _stateLock = new();
    private readonly PolicyState _state = new();
    private readonly Random _random = new();
    private bool _minDelayWarningLogged;
    private bool _maxDelayWarningLogged;

    private KalamikPolicy()
    {
    }

    public Uri BaseUri => _baseUri;

    public double SamplingRatio => 0.30d;

    public bool PreferSitemap
    {
        get
        {
            lock (_stateLock)
            {
                return _state.SitemapChecked && _state.SitemapAvailable;
            }
        }
    }

    public bool NeedsSitemapProbe
    {
        get
        {
            lock (_stateLock)
            {
                return !_state.SitemapChecked;
            }
        }
    }

    public string NormalizeUrl(string url)
    {
        var uri = EnsureAbsoluteUri(url);
        var builder = new UriBuilder(uri)
        {
            Scheme = _baseUri.Scheme,
            Port = -1,
            Host = _baseUri.Host,
            Fragment = string.Empty
        };

        builder.Path = NormalizePath(builder.Path);
        var normalizedQuery = NormalizeQuery(builder.Query);
        builder.Query = normalizedQuery;
        return builder.Uri.AbsoluteUri.TrimEnd('/');
    }

    public bool IsUrlAllowed(string url, KalamikUrlKind kind = KalamikUrlKind.Product)
    {
        var uri = EnsureAbsoluteUri(NormalizeUrl(url));
        var path = uri.AbsolutePath;
        if (ExcludePaths.Any(prefix => path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)))
        {
            return false;
        }

        return kind switch
        {
            KalamikUrlKind.Product => ProductPaths.Any(prefix => path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)),
            KalamikUrlKind.VariantApi => ProductPaths.Any(prefix => path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)),
            KalamikUrlKind.List => ListPaths.Any(prefix => path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)),
            KalamikUrlKind.WarmUp => path.Equals("/", StringComparison.OrdinalIgnoreCase) ||
                                     path.Equals("/fa", StringComparison.OrdinalIgnoreCase) ||
                                     path.Equals("/fa/", StringComparison.OrdinalIgnoreCase),
            _ => false
        };
    }

    public async Task<PolicyWaitResult> WaitForTurnAsync(KalamikRequestIntent intent, CancellationToken cancellationToken)
    {
        PolicyWaitResult decision;
        lock (_stateLock)
        {
            var now = DateTimeOffset.UtcNow;
            if (_state.CircuitOpenUntil > now)
            {
                decision = PolicyWaitResult.CircuitOpen(_state.CircuitOpenUntil, _state.CircuitReason);
                _state.Skipped++;
            }
            else
            {
                var next = CalculateNextAllowed(now);
                decision = PolicyWaitResult.Allow(next, next - now);
            }
        }

        if (!decision.CanProceed)
        {
            return decision;
        }

        if (decision.Delay > TimeSpan.Zero)
        {
            await Task.Delay(decision.Delay, cancellationToken);
        }

        RegisterAttempt();
        return decision;
    }

    public void RegisterAttempt()
    {
        lock (_stateLock)
        {
            var timestamp = DateTimeOffset.UtcNow;
            _state.Attempted++;
            _state.Inflight++;
            _state.MinuteWindow.Enqueue(timestamp);
            _state.HourWindow.Enqueue(timestamp);
            TrimWindows(timestamp);

            _state.RequestsInBatch++;
            if (_state.RequestsInBatch >= BatchSize)
            {
                _state.BatchPauseUntil = timestamp.AddMilliseconds(BatchPauseMs);
                _state.RequestsInBatch = 0;
            }
        }
    }

    public void RecordSuccess()
    {
        lock (_stateLock)
        {
            _state.Success++;
            _state.FailureCount = 0;
            _state.TransientFailureCount = 0;
            _state.CurrentBackoffMs = 0;
            _state.ConsecutiveCaptchas = 0;
            _state.CaptchaTierLevel = 0;
            _state.LastCaptchaCircuitAt = DateTimeOffset.MinValue;
            if (_state.CircuitOpenUntil <= DateTimeOffset.UtcNow)
            {
                _state.CircuitReason = null;
            }

            MarkRequestComplete();
        }
    }

    public void RecordSkip(string reason)
    {
        lock (_stateLock)
        {
            _state.Skipped++;
            if (!string.IsNullOrEmpty(reason))
            {
                _state.CircuitReason = reason;
            }
        }
    }

    public void RecordCaptcha(string reason, CaptchaSeverity severity)
    {
        var normalizedReason = string.IsNullOrWhiteSpace(reason) ? "captcha" : reason;
        lock (_stateLock)
        {
            _state.CaptchaHits++;
            _state.ConsecutiveCaptchas++;
            var now = DateTimeOffset.UtcNow;

            if (severity == CaptchaSeverity.Hard)
            {
                var duration = ResolveTierDuration(3);
                var until = TripCircuitInternal($"{normalizedReason} (hard)", duration);
                _state.CaptchaTierLevel = 3;
                _state.LastCaptchaCircuitAt = now;
                _state.ConsecutiveCaptchas = 0;
                MarkRequestComplete();

                // Hard CAPTCHA = session is burned, request refresh
                RequestSessionRefresh($"Hard CAPTCHA: {normalizedReason}");

                Log.Warning(
                    "Hard CAPTCHA detected — circuit opened until {Utc}. Reason={Reason}. Session refresh queued.",
                    until.ToString("O", CultureInfo.InvariantCulture),
                    normalizedReason);
                return;
            }

            if (_state.ConsecutiveCaptchas >= 2)
            {
                var tier = DetermineNextTier(now);
                var duration = ResolveTierDuration(tier);
                var until = TripCircuitInternal($"{normalizedReason} (tier {tier})", duration);
                _state.CaptchaTierLevel = tier;
                _state.LastCaptchaCircuitAt = now;
                _state.ConsecutiveCaptchas = 0;
                MarkRequestComplete();

                // Tier 2+ = session likely fingerprinted, request refresh
                if (tier >= 2)
                {
                    RequestSessionRefresh($"CAPTCHA tier {tier}: {normalizedReason}");
                }

                Log.Warning(
                    "Soft CAPTCHA streak triggered tier {Tier} pause ({Duration}). Next allowed at {Utc}",
                    tier,
                    duration,
                    until.ToString("O", CultureInfo.InvariantCulture));
                if (tier >= 3)
                {
                    Log.Error("Kalamik CAPTCHA tier 3 reached — manual intervention recommended.");
                }
                return;
            }

            _state.CircuitReason = normalizedReason;
            MarkRequestComplete();
            Log.Warning("Soft CAPTCHA detected — waiting for warm-up before retry. Reason={Reason}", normalizedReason);
        }
    }

    private int DetermineNextTier(DateTimeOffset now)
    {
        if (_state.LastCaptchaCircuitAt == DateTimeOffset.MinValue ||
            now - _state.LastCaptchaCircuitAt > CaptchaTierResetWindow)
        {
            _state.CaptchaTierLevel = 0;
        }

        return _state.CaptchaTierLevel switch
        {
            0 => 1,
            1 => 2,
            _ => 3
        };
    }

    private TimeSpan ResolveTierDuration(int tier)
    {
        if (tier == 1)
        {
            return ParseDurationFromEnv("KALAMIK_TIER1_MINUTES", TierOnePause, treatValueAsHours: false);
        }

        if (tier == 2)
        {
            return ParseDurationFromEnv("KALAMIK_TIER2_MINUTES", TierTwoPause, treatValueAsHours: false);
        }

        var min = ParseDurationFromEnv("KALAMIK_TIER3_MIN_HOURS", TierThreeMinPause, treatValueAsHours: true);
        var max = ParseDurationFromEnv("KALAMIK_TIER3_MAX_HOURS", TierThreeMaxPause, treatValueAsHours: true);
        if (max < min)
        {
            max = min;
        }

        return min + CalculateTierThreeJitter(min, max);
    }

    private static TimeSpan ParseDurationFromEnv(string key, TimeSpan defaultValue, bool treatValueAsHours)
    {
        var raw = Environment.GetEnvironmentVariable(key);
        if (string.IsNullOrWhiteSpace(raw))
        {
            return defaultValue;
        }

        if (!double.TryParse(raw, NumberStyles.Any, CultureInfo.InvariantCulture, out var value) || value < 0)
        {
            return defaultValue;
        }

        return treatValueAsHours ? TimeSpan.FromHours(value) : TimeSpan.FromMinutes(value);
    }

    private TimeSpan CalculateTierThreeJitter(TimeSpan min, TimeSpan max)
    {
        var range = max - min;
        if (range <= TimeSpan.Zero)
        {
            return TimeSpan.Zero;
        }

        var ms = _random.NextDouble() * range.TotalMilliseconds;
        return TimeSpan.FromMilliseconds(ms);
    }

    public void RecordHttpFailure(int statusCode, bool countTowardsCircuit, bool retryable)
    {
        lock (_stateLock)
        {
            if (countTowardsCircuit && IsCircuitEligibleForTrip(statusCode))
            {
                _state.FailureCount++;
                if (_state.FailureCount >= FailureThreshold)
                {
                    TripCircuitInternal($"Repeated HTTP failures ({statusCode})", CircuitCooldown);
                }
            }

            if (retryable)
            {
                _state.TransientFailureCount = Math.Min(_state.TransientFailureCount + 1, MaxTransientRetries);
                var backoffMs = Math.Min(BackoffMaxMs, BackoffBaseDelayMs * Math.Pow(BackoffMultiplier, _state.TransientFailureCount - 1));
                _state.CurrentBackoffMs = Math.Max(_state.CurrentBackoffMs, backoffMs);
            }
            else
            {
                _state.TransientFailureCount = 0;
                _state.CurrentBackoffMs = 0;
            }

            MarkRequestComplete();
        }
    }

    public void RecordRetry()
    {
        lock (_stateLock)
        {
            _state.Retries++;
        }
    }

    public bool IsRetryable(HttpStatusCode statusCode) => RetryableStatusCodes.Contains(statusCode);

    public CaptchaDetectionResult DetectCaptcha(string requestUrl, string? finalUrl, string? contentType, KalamikRequestIntent intent, string? body)
    {
        // Check 1: Redirect to CAPTCHA page (HARD)
        if (!string.IsNullOrEmpty(finalUrl) &&
            finalUrl.IndexOf("/cap.php", StringComparison.OrdinalIgnoreCase) >= 0)
        {
            return new CaptchaDetectionResult(true, "redirected_to_cap.php", finalUrl, CaptchaSeverity.Hard);
        }

        var expectsHtml = intent == KalamikRequestIntent.HtmlDocument;

        // Check 2: Content-type mismatch - got image when expecting HTML (HARD)
        if (expectsHtml && !string.IsNullOrEmpty(contentType))
        {
            var normalized = contentType.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).FirstOrDefault();
            if (!string.IsNullOrEmpty(normalized) &&
                ImageContentTypes.Any(t => t.Equals(normalized, StringComparison.OrdinalIgnoreCase)))
            {
                return new CaptchaDetectionResult(true, $"content-type={normalized}", normalized, CaptchaSeverity.Hard);
            }
        }

        if (expectsHtml && !string.IsNullOrWhiteSpace(body))
        {
            // Early exit: If product content is present, the page loaded successfully
            // Many sites include reCAPTCHA scripts preloaded even when not actively challenging
            var hasProductContent = body.IndexOf("productPage", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                    body.IndexOf("product-title", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                    body.IndexOf("productPageSingle", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                    body.IndexOf("productPage__item__price", StringComparison.OrdinalIgnoreCase) >= 0;
            if (hasProductContent)
            {
                // Product content is present - no blocking CAPTCHA
                return CaptchaDetectionResult.None;
            }

            // Check 3: Google reCAPTCHA indicators (HARD - requires human solving)
            // Only check if product content is NOT present
            foreach (var indicator in GoogleRecaptchaIndicators)
            {
                if (body.IndexOf(indicator, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return new CaptchaDetectionResult(true, $"google-recaptcha={indicator}", indicator, CaptchaSeverity.Hard);
                }
            }

            // Check 4: Kalamik custom CAPTCHA indicators (SOFT - may recover with retry)
            foreach (var indicator in HtmlCaptchaIndicators)
            {
                if (body.IndexOf(indicator, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return new CaptchaDetectionResult(true, $"html-indicator={indicator}", indicator, CaptchaSeverity.Soft);
                }
            }

            // Check 5: Soft hints - page content suggests CAPTCHA challenge (SOFT)
            foreach (var hint in SoftCaptchaHints)
            {
                if (body.IndexOf(hint, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return new CaptchaDetectionResult(true, $"soft-hint={hint}", hint, CaptchaSeverity.Soft);
                }
            }

            // Check 6: Very short response body with no product data (potential block page)
            if (body.Length < 2000 &&
                body.IndexOf("product", StringComparison.OrdinalIgnoreCase) < 0 &&
                body.IndexOf("price", StringComparison.OrdinalIgnoreCase) < 0 &&
                (body.IndexOf("blocked", StringComparison.OrdinalIgnoreCase) >= 0 ||
                 body.IndexOf("مسدود", StringComparison.OrdinalIgnoreCase) >= 0 ||
                 body.IndexOf("دسترسی", StringComparison.OrdinalIgnoreCase) >= 0))
            {
                return new CaptchaDetectionResult(true, "suspected-block-page", "short-body-no-product", CaptchaSeverity.Soft);
            }
        }

        return CaptchaDetectionResult.None;
    }

    public void LogSummaryIfIdle()
    {
        PolicySnapshot? snapshot = null;
        lock (_stateLock)
        {
            if (_state.Attempted == 0 ||
                _state.Inflight > 0 ||
                _state.Attempted == _state.LastSummaryAttempt)
            {
                return;
            }

            _state.LastSummaryAttempt = _state.Attempted;
            snapshot = new PolicySnapshot(
                _state.Attempted,
                _state.Success,
                _state.Skipped,
                _state.Retries,
                _state.CaptchaHits,
                _state.CircuitTrips,
                _state.NextAllowedAt,
                _state.CircuitReason,
                _state.CircuitOpenUntil > DateTimeOffset.MinValue ? _state.CircuitOpenUntil : null);
        }

        if (snapshot.HasValue)
        {
            var snap = snapshot.Value;
            Log.Information(
                "Kalamik crawler summary Attempted={Attempted} Success={Success} Skipped={Skipped} Retries={Retries} CaptchaHits={CaptchaHits} CircuitTrips={CircuitTrips} NextAllowedAt={NextAllowedAt} CircuitReason={CircuitReason}",
                snap.Attempted,
                snap.Success,
                snap.Skipped,
                snap.Retries,
                snap.CaptchaHits,
                snap.CircuitTrips,
                snap.NextAllowedAt?.ToString("O", CultureInfo.InvariantCulture),
                snap.CircuitReason);
        }
    }

    public void SetSitemapAvailability(bool available)
    {
        lock (_stateLock)
        {
            _state.SitemapChecked = true;
            _state.SitemapAvailable = available;
        }
    }

    /// <summary>
    /// Checks if a session refresh is needed (after circuit breaker cooldown from CAPTCHA).
    /// Caller should clear cookies and re-warm if this returns true.
    /// </summary>
    public bool ConsumeSessionRefreshFlag()
    {
        lock (_sessionRefreshLock)
        {
            if (!_sessionRefreshRequired)
            {
                return false;
            }

            _sessionRefreshRequired = false;
            Log.Information("Kalamik session refresh flag consumed - cookies should be cleared.");
            return true;
        }
    }

    /// <summary>
    /// Returns true if session refresh is pending (without consuming the flag).
    /// </summary>
    public bool IsSessionRefreshPending
    {
        get
        {
            lock (_sessionRefreshLock)
            {
                return _sessionRefreshRequired;
            }
        }
    }

    private void RequestSessionRefresh(string reason)
    {
        lock (_sessionRefreshLock)
        {
            if (!_sessionRefreshRequired)
            {
                _sessionRefreshRequired = true;
                Log.Warning("Kalamik session refresh requested: {Reason}", reason);
            }
        }
    }

    public void ResetForTesting()
    {
        lock (_stateLock)
        {
            _state.Reset();
            _minDelayWarningLogged = false;
            _maxDelayWarningLogged = false;
        }
    }

    internal void ForceCircuitForTesting(DateTimeOffset until, string? reason = null)
    {
        lock (_stateLock)
        {
            _state.CircuitOpenUntil = until;
            _state.CircuitReason = reason;
        }
    }

    internal double CalculateDelayMsForTesting(double baseRandom, double jitterRandom, double? overrideBackoff = null)
    {
        var (minMs, maxMs) = ResolveDelayBounds();
        var baseRatio = Math.Clamp(baseRandom, 0d, 1d);
        var baseMs = minMs.Equals(maxMs)
            ? minMs
            : minMs + ((maxMs - minMs) * baseRatio);

        var amplitudeRatio = Math.Abs(Math.Clamp(jitterRandom, 0d, 1d) - 0.5d) * 2d;
        var jitterAmplitude = DefaultJitterMaxMs.Equals(DefaultJitterMinMs)
            ? DefaultJitterMinMs
            : DefaultJitterMinMs + amplitudeRatio * (DefaultJitterMaxMs - DefaultJitterMinMs);
        var jitterDirection = jitterRandom >= 0.5d ? 1d : -1d;
        var jitter = jitterAmplitude * jitterDirection;

        var backoff = overrideBackoff ?? _state.CurrentBackoffMs;
        return Math.Max(0d, baseMs + jitter + backoff);
    }

    internal double GetCurrentBackoffMsForTesting()
    {
        lock (_stateLock)
        {
            return _state.CurrentBackoffMs;
        }
    }

    internal (double MinMs, double MaxMs) GetDelayBoundsForTesting() => ResolveDelayBounds();

    public PolicySnapshot CaptureSnapshot()
    {
        lock (_stateLock)
        {
            return new PolicySnapshot(
                _state.Attempted,
                _state.Success,
                _state.Skipped,
                _state.Retries,
                _state.CaptchaHits,
                _state.CircuitTrips,
                _state.NextAllowedAt,
                _state.CircuitReason,
                _state.CircuitOpenUntil > DateTimeOffset.MinValue ? _state.CircuitOpenUntil : null);
        }
    }

    internal KalamikHostStateSnapshot CaptureHostState()
    {
        lock (_stateLock)
        {
            var now = DateTimeOffset.UtcNow;
            var state = KalamikCircuitState.Closed;
            DateTimeOffset? circuitUntil = null;
            TimeSpan? pause = null;

            if (_state.CircuitOpenUntil > now)
            {
                state = KalamikCircuitState.Open;
                circuitUntil = _state.CircuitOpenUntil;
                pause = circuitUntil - now;
            }
            else if (_state.CurrentBackoffMs > 0)
            {
                state = KalamikCircuitState.HalfOpen;
                pause = TimeSpan.FromMilliseconds(_state.CurrentBackoffMs);
            }

            return new KalamikHostStateSnapshot(
                state,
                _state.NextAllowedAt,
                circuitUntil,
                pause,
                _state.CircuitReason,
                _state.CurrentBackoffMs,
                _state.Inflight,
                _state.ConsecutiveCaptchas,
                _state.CaptchaTierLevel);
        }
    }

    internal bool TryGetCircuitState(out DateTimeOffset until, out string? reason)
    {
        lock (_stateLock)
        {
            until = _state.CircuitOpenUntil;
            reason = _state.CircuitReason;
            return until > DateTimeOffset.UtcNow;
        }
    }

    private Uri EnsureAbsoluteUri(string url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri))
        {
            return new Uri(_baseUri, url);
        }

        if (!uri.Host.EndsWith("kalamik.com", StringComparison.OrdinalIgnoreCase))
        {
            return new Uri(_baseUri, uri.PathAndQuery);
        }

        return uri;
    }

    private static string NormalizePath(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return "/";
        }

        return path.StartsWith('/') ? path : "/" + path;
    }

    private string NormalizeQuery(string query)
    {
        if (string.IsNullOrWhiteSpace(query))
        {
            return string.Empty;
        }

        var map = ParseQueryString(query);
        var filtered = new SortedDictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var kvp in map)
        {
            var key = kvp.Key;
            if (string.IsNullOrWhiteSpace(key) || ShouldDropQueryKey(key))
            {
                continue;
            }

            filtered[key] = kvp.Value;
        }

        if (filtered.Count == 0)
        {
            return string.Empty;
        }

        var builder = new StringBuilder();
        foreach (var kvp in filtered)
        {
            if (builder.Length > 0)
            {
                builder.Append('&');
            }

            builder.Append(Uri.EscapeDataString(kvp.Key));
            if (!string.IsNullOrEmpty(kvp.Value))
            {
                builder.Append('=');
                builder.Append(Uri.EscapeDataString(kvp.Value));
            }
        }

        return builder.ToString();
    }

    private static Dictionary<string, string> ParseQueryString(string query)
    {
        var dict = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var trimmed = query.TrimStart('?');
        if (string.IsNullOrWhiteSpace(trimmed))
        {
            return dict;
        }

        var pairs = trimmed.Split('&', StringSplitOptions.RemoveEmptyEntries);
        foreach (var pair in pairs)
        {
            var parts = pair.Split('=', 2);
            var key = Uri.UnescapeDataString(parts[0]);
            var value = parts.Length > 1 ? Uri.UnescapeDataString(parts[1]) : string.Empty;
            dict[key] = value;
        }

        return dict;
    }

    private bool ShouldDropQueryKey(string key)
    {
        if (TrackingKeys.Any(k => k.Equals(key, StringComparison.OrdinalIgnoreCase)))
        {
            return true;
        }

        if (TrackingPrefixes.Any(prefix => key.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)))
        {
            return true;
        }

        return NoiseQueryKeys.Any(noise => noise.Equals(key, StringComparison.OrdinalIgnoreCase));
    }

    private DateTimeOffset CalculateNextAllowed(DateTimeOffset now)
    {
        var delayMs = CalculateDelayMilliseconds();
        var candidate = now.AddMilliseconds(delayMs);
        candidate = EnforceWindows(candidate, now);
        _state.NextAllowedAt = candidate;
        return candidate;
    }

    private double CalculateDelayMilliseconds()
    {
        var (minMs, maxMs) = ResolveDelayBounds();
        var baseMs = minMs.Equals(maxMs)
            ? minMs
            : minMs + _random.NextDouble() * (maxMs - minMs);
        var jitterAmplitude = DefaultJitterMaxMs.Equals(DefaultJitterMinMs)
            ? DefaultJitterMinMs
            : DefaultJitterMinMs + _random.NextDouble() * (DefaultJitterMaxMs - DefaultJitterMinMs);
        var jitterDirection = _random.NextDouble() < 0.5 ? -1d : 1d;
        var jitter = jitterAmplitude > 0
            ? jitterAmplitude * jitterDirection
            : 0d;

        return Math.Max(0d, baseMs + jitter + _state.CurrentBackoffMs);
    }

    private (double MinMs, double MaxMs) ResolveDelayBounds()
    {
        var minEnv = Environment.GetEnvironmentVariable("KALAMIK_DELAY_MIN_SECONDS");
        var maxEnv = Environment.GetEnvironmentVariable("KALAMIK_DELAY_MAX_SECONDS");

        var min = ParseDelay(minEnv, DefaultMinDelayMs, ref _minDelayWarningLogged, "KALAMIK_DELAY_MIN_SECONDS");
        var max = ParseDelay(maxEnv, DefaultMaxDelayMs, ref _maxDelayWarningLogged, "KALAMIK_DELAY_MAX_SECONDS");

        if (max < min)
        {
            max = Math.Max(min, DefaultMaxDelayMs);
        }

        return (min, max);
    }

    private double ParseDelay(string? value, double @default, ref bool logged, string key)
    {
        if (!string.IsNullOrWhiteSpace(value) &&
            double.TryParse(value, NumberStyles.Any, CultureInfo.InvariantCulture, out var seconds) &&
            seconds > 0)
        {
            return seconds * 1000d;
        }

        if (!logged && !string.IsNullOrWhiteSpace(value))
        {
            Log.Warning("Kalamik delay configuration invalid for {Key}='{Value}', falling back to defaults.", key, value);
            logged = true;
        }

        return @default;
    }

    private DateTimeOffset EnforceWindows(DateTimeOffset candidate, DateTimeOffset now)
    {
        TrimWindows(now);

        if (_state.MinuteWindow.Count >= MaxRequestsPerMinute)
        {
            var earliest = _state.MinuteWindow.Peek().Add(OneMinute);
            if (earliest > candidate)
            {
                candidate = earliest;
            }
        }

        if (_state.HourWindow.Count >= MaxRequestsPerHour)
        {
            var earliest = _state.HourWindow.Peek().Add(OneHour);
            if (earliest > candidate)
            {
                candidate = earliest;
            }
        }

        if (_state.BatchPauseUntil > candidate)
        {
            candidate = _state.BatchPauseUntil;
        }

        return candidate;
    }

    private void TrimWindows(DateTimeOffset now)
    {
        while (_state.MinuteWindow.Count > 0 && now - _state.MinuteWindow.Peek() >= OneMinute)
        {
            _state.MinuteWindow.Dequeue();
        }

        while (_state.HourWindow.Count > 0 && now - _state.HourWindow.Peek() >= OneHour)
        {
            _state.HourWindow.Dequeue();
        }
    }

    private DateTimeOffset TripCircuitInternal(string reason, TimeSpan duration, bool logDefaultMessage = true)
    {
        var until = DateTimeOffset.UtcNow.Add(duration);
        _state.CircuitOpenUntil = until;
        _state.CircuitReason = reason;
        _state.CircuitTrips++;
        if (logDefaultMessage)
        {
            Log.Warning(
                "Kalamik circuit breaker opened for {Duration} due to {Reason}. Next allowed at {NextAllowed}",
                duration,
                reason,
                until.ToString("O", CultureInfo.InvariantCulture));
        }

        return until;
    }

    private void MarkRequestComplete()
    {
        if (_state.Inflight > 0)
        {
            _state.Inflight--;
        }
    }

    private static bool IsCircuitEligibleForTrip(int statusCode)
    {
        return statusCode == (int)HttpStatusCode.TooManyRequests ||
               statusCode == (int)HttpStatusCode.ServiceUnavailable;
    }

    private sealed class PolicyState
    {
        public Queue<DateTimeOffset> MinuteWindow { get; } = new();
        public Queue<DateTimeOffset> HourWindow { get; } = new();
        public DateTimeOffset NextAllowedAt { get; set; } = DateTimeOffset.UtcNow;
        public DateTimeOffset CircuitOpenUntil { get; set; } = DateTimeOffset.MinValue;
        public string? CircuitReason { get; set; }
        public int FailureCount { get; set; }
        public int TransientFailureCount { get; set; }
        public double CurrentBackoffMs { get; set; }
        public int RequestsInBatch { get; set; }
        public DateTimeOffset BatchPauseUntil { get; set; } = DateTimeOffset.MinValue;
        public int Attempted { get; set; }
        public int Success { get; set; }
        public int Skipped { get; set; }
        public int Retries { get; set; }
        public int CaptchaHits { get; set; }
        public int CircuitTrips { get; set; }
        public int Inflight { get; set; }
        public int LastSummaryAttempt { get; set; }
        public bool SitemapChecked { get; set; }
        public bool SitemapAvailable { get; set; }
        public int ConsecutiveCaptchas { get; set; }
        public int CaptchaTierLevel { get; set; }
        public DateTimeOffset LastCaptchaCircuitAt { get; set; } = DateTimeOffset.MinValue;

        public void Reset()
        {
            MinuteWindow.Clear();
            HourWindow.Clear();
            NextAllowedAt = DateTimeOffset.UtcNow;
            CircuitOpenUntil = DateTimeOffset.MinValue;
            CircuitReason = null;
            FailureCount = 0;
            TransientFailureCount = 0;
            CurrentBackoffMs = 0;
            RequestsInBatch = 0;
            BatchPauseUntil = DateTimeOffset.MinValue;
            Attempted = 0;
            Success = 0;
            Skipped = 0;
            Retries = 0;
            CaptchaHits = 0;
            CircuitTrips = 0;
            Inflight = 0;
            LastSummaryAttempt = 0;
            SitemapChecked = false;
            SitemapAvailable = false;
            ConsecutiveCaptchas = 0;
            CaptchaTierLevel = 0;
            LastCaptchaCircuitAt = DateTimeOffset.MinValue;
        }
    }
}
