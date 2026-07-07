# Time Policy

This document describes the time handling policy for the VWare solution to prevent timezone-related bugs.

## TL;DR

| What | Do | Don't |
|------|----|----|
| Current time | `DateTimeOffset.UtcNow` or `IAppClock` | `DateTime.Now`, `DateTimeOffset.Now` |
| Storage | UTC (DateTimeOffset preferred) | Local time |
| Display | `IAppClock.FormatTehran()` Gregorian | `.ToFa()`, Persian calendar |
| Parsing | `TimeGuards.ParseIso8601ToUtc()` | `DateTime.Parse(string)` |
| Duration | `Stopwatch` | `DateTime.Now - start` |

## Core Principles

1. **Store UTC** - All persistent timestamps (database, files, logs) must be in UTC
2. **Display Tehran** - All user-facing timestamps must be displayed in Tehran business timezone via `IAppClock`
3. **No DateTime.Now** - Use `DateTimeOffset.UtcNow` or `IAppClock.UtcNow/TehranNow`
4. **No Persian Calendar** - No `.ToFa()` conversions; use Gregorian format only
5. **Fail Fast** - Any `DateTimeKind.Unspecified` must throw, not silently assume

## Static Enforcement (Build-Time)

The solution uses the **Banned API Analyzer** to enforce the time policy at compile time.

### Banned APIs (RS0030 Error)

These APIs will cause build errors:

| Banned API | Reason | Use Instead |
|------------|--------|-------------|
| `DateTime.Now` | Server timezone dependent | `DateTimeOffset.UtcNow` |
| `DateTime.Today` | Server timezone dependent | `DateTimeOffset.UtcNow.Date` |
| `DateTimeOffset.Now` | Server timezone dependent | `DateTimeOffset.UtcNow` |
| `TimeZoneInfo.Local` | Server timezone dependent | `IAppClock.BusinessTimeZone` |
| `DateTime.Parse(string)` | May produce Unspecified Kind | `TimeGuards.ParseIso8601ToUtc()` |
| `.ToFa(...)` | Persian calendar output | `IAppClock.FormatTehran()` |

### Configuration Files

- `.editorconfig` - Sets RS0030 severity to error
- `Directory.Build.props` - Adds the analyzer package
- `BannedSymbols.txt` - Lists all banned APIs with messages

## Approved Patterns

### Getting Current Time

```csharp
// For UTC timestamps (storage, logging, APIs)
var utcNow = DateTimeOffset.UtcNow;

// For Tehran business time display (via DI)
var tehranNow = _clock.TehranNow;
var formatted = _clock.FormatTehran(_clock.TehranNow, "yyyy-MM-dd HH:mm:ss");

// For sheet titles
string sheetTitle = _clock.FormatTehran(_clock.TehranNow, "yyyy-MM-dd_HH-mm-ss");

// In static contexts without DI
var utcNow = TimeGuards.UtcNow();
```

### Duration Measurement

```csharp
// Use Stopwatch for accurate duration tracking
var stopwatch = System.Diagnostics.Stopwatch.StartNew();
// ... do work ...
stopwatch.Stop();
_logger.Information("Operation took {Duration}", stopwatch.Elapsed);
```

### Parsing Timestamps

```csharp
// Preferred: Use TimeGuards for ISO 8601 strings with offset
var dto = TimeGuards.ParseIso8601ToUtc(isoString, "SnappShop.CreatedAt");

// For nullable handling
var dto = TimeGuards.TryParseIso8601ToUtc(maybeNull, "Api.OptionalDate");

// For date-only fields (Tehran local date -> UTC midnight)
var utcMidnight = TimeGuards.ParseTehranDateToUtc("2024-01-15", tehranZone, "Discount.StartDate");
```

### Converting DateTime to DateTimeOffset

```csharp
// If Kind is known to be UTC or Local, use DateTimeUtcConverter
var dto = DateTimeUtcConverter.EnsureUtc(dateTime);

// If source timezone is known (e.g., from specific API)
var dto = DateTimeUtcConverter.EnsureUtc(dateTime, tehranTimeZone);

// For legacy DB reads (assumes UTC was intended)
var dt = TimeGuards.AssumeUtcFromLegacyDb(dbDateTime, "Product.InsertDateTime");
```

### JSON Serialization

```csharp
// Use time policy options for all JSON serialization
var json = JsonSerializer.Serialize(obj, TimePolicyJsonOptions.Strict);
var obj = JsonSerializer.Deserialize<T>(json, TimePolicyJsonOptions.Strict);

// Or apply to existing options
TimePolicyJsonOptions.ApplyTimePolicyConverters(options, strict: true);
```

## Runtime Safety (TimeGuards)

Use `TimeGuards` at external boundaries:

### At Webhook Handlers

```csharp
// Validate incoming timestamps are UTC
public async Task HandleWebhook(WebhookPayload payload)
{
    var createdAtUtc = TimeGuards.RequireUtc(payload.CreatedAt, "Webhook.CreatedAt");
    // ...
}
```

### At HTTP Client Responses

```csharp
// Normalize API response timestamps to UTC
var tokenResponse = await client.RefreshTokenAsync();
var expiryUtc = TimeGuards.FromApiResponse(tokenResponse.ExpireDate, "TapsiShop.TokenExpiry");
```

### At CSV/Sheet Ingestion

```csharp
// Parse ISO 8601 with validation
var crawledAt = TimeGuards.ParseIso8601ToUtc(row["timestamp"], "Sheet.CrawledAt");

// Or for date-only columns
var startDate = TimeGuards.ParseTehranDateToUtc(row["start_date"], tehranZone, "Sheet.StartDate");
```

### At Database Reads (Legacy)

```csharp
// For legacy columns that may be Unspecified
var insertedAt = TimeGuards.AssumeUtcFromLegacyDb(entity.InsertDateTime, "SnappShopProduct.InsertDateTime");
```

## Prohibited Patterns

These patterns are detected by guardrail tests and will fail the build:

| Prohibited | Use Instead |
|------------|-------------|
| `DateTime.Now` | `DateTimeOffset.UtcNow` or `IAppClock.TehranNow` |
| `DateTimeOffset.Now` | `DateTimeOffset.UtcNow` |
| `DateTime.Today` | `DateTimeOffset.UtcNow.Date` or `IAppClock.TehranNow.Date` |
| `.ToFa("yyyy-MM-dd")` | `IAppClock.FormatTehran(dto, "yyyy-MM-dd")` |
| `DateTime.Now - startTime` | `Stopwatch.Elapsed` |
| `TimeZoneInfo.Local` | `IAppClock.BusinessTimeZone` or `TimeZoneInfo.Utc` |
| `DateTime.Parse(s)` | `TimeGuards.ParseIso8601ToUtc(s, context)` |

## IAppClock Interface

The `IAppClock` interface provides centralized time operations:

```csharp
public interface IAppClock
{
    DateTimeOffset UtcNow { get; }
    DateTimeOffset TehranNow { get; }
    DateTimeOffset ToTehran(DateTimeOffset utcOrOffset);
    string FormatTehran(DateTimeOffset utcOrOffset, string format);
    string TehranDate(DateTimeOffset utcOrOffset, string format);
    TimeZoneInfo BusinessTimeZone { get; }
}
```

### Registration

```csharp
// In Program.cs or Startup.cs
services.Configure<AppClockOptions>(configuration.GetSection("AppClock"));
services.AddSingleton<IAppClock, AppClock>();
```

### Configuration

```json
{
  "AppClock": {
    "BusinessTimeZone": "Asia/Tehran"
  }
}
```

## Handling Ambiguous Timestamps

When receiving a `DateTime` from external sources (APIs, files, etc.):

### If Kind is Unspecified

**Fail-fast approach (preferred):**
```csharp
// This will throw InvalidOperationException for Unspecified
var dto = DateTimeUtcConverter.EnsureUtc(dateTime);
```

**Known source timezone:**
```csharp
// Only use this if you KNOW the source is Tehran time
var tehranZone = TimeZoneInfo.FindSystemTimeZoneById("Iran Standard Time");
var dto = DateTimeUtcConverter.EnsureUtc(dateTime, tehranZone);
```

### API Response Handling

When handling DateTimeOffset from API responses:

```csharp
// Convert to UTC immediately for storage
var expiryUtc = TimeGuards.FromApiResponse(response.ExpireDate, "TapsiShop.Expiry");

// All comparisons should use UtcNow
if (expiryUtc <= DateTimeOffset.UtcNow.AddDays(1))
{
    // Token needs refresh
}
```

## JSON Serialization Policy

### System.Text.Json

Use `TimePolicyJsonOptions`:

```csharp
// Strict: rejects ambiguous timestamps
var json = JsonSerializer.Serialize(obj, TimePolicyJsonOptions.Strict);
var obj = JsonSerializer.Deserialize<T>(json, TimePolicyJsonOptions.Strict);

// Lenient: backwards compatibility (assumes UTC for ambiguous)
var obj = JsonSerializer.Deserialize<T>(json, TimePolicyJsonOptions.Lenient);
```

### Newtonsoft.Json

Configure with UTC handling:

```csharp
JsonSerializerSettings settings = new JsonSerializerSettings
{
    DateTimeZoneHandling = DateTimeZoneHandling.Utc,
    DateParseHandling = DateParseHandling.DateTimeOffset,
    DateFormatHandling = DateFormatHandling.IsoDateFormat,
    DateFormatString = "yyyy-MM-ddTHH:mm:ss.fffZ"
};
```

## Guardrail Tests

The solution includes automated tests that scan for prohibited patterns:

- `SolutionTimePolicyGuardrailTests` - Scans Client/, Services/, Viravin.*/, Domains/
- `DateTimeUtcConverterTests` - Validates fail-fast behavior for ambiguous timestamps
- `TimeGuardsTests` - Validates runtime guards
- `TimePolicyJsonConverterTests` - Validates JSON serialization
- `AppClockTests` - Validates timezone conversions and formatting

Run guardrails:
```bash
# Run all time policy tests
dotnet test --filter "FullyQualifiedName~TimePolicy|FullyQualifiedName~TimeGuards|FullyQualifiedName~AppClock"

# Run just the guardrail scans
dotnet test --filter "FullyQualifiedName~TimePolicyGuardrail"
```

## Whitelisting Legacy Code

If legacy code cannot be immediately fixed, add to the whitelist in `SolutionTimePolicyGuardrailTests.cs`:

```csharp
private static readonly string[] WhitelistedFiles =
{
    @"SomeLegacy\File.cs" // Reason: [documented justification]
};
```

**Important:** Whitelisting should be rare and temporary. Document the reason and create a follow-up task to fix.

## Common Scenarios

### Google Sheets Title

```csharp
// Before (prohibited)
string title = $"{DateTime.Now.ToFa("yyyy-MM-dd")}_{DateTime.Now:HH-mm-ss}";

// After (correct)
string title = _clock.FormatTehran(_clock.TehranNow, "yyyy-MM-dd_HH-mm-ss");
```

### Discount Start/End Dates

```csharp
// Before (prohibited)
DiscountStartDate = $"{DateTime.Now.ToFa("yyyy")}/{DateTime.Now.ToFa("MM")}/01";

// After (correct)
var tehran = _clock.TehranNow;
DiscountStartDate = $"{tehran.Year:0000}/{tehran.Month:00}/01";
```

### Log Timestamps

```csharp
// Before (prohibited)
Console.WriteLine($"Start at {DateTime.Now.ToFa("yyyy-MM-dd")} {DateTime.Now:HH:mm:ss}");

// After (correct)
Console.WriteLine($"Start at {_clock.FormatTehran(_clock.TehranNow, "yyyy-MM-dd HH:mm:ss")}");
```

## Cross-Platform Timezone IDs

The `AppClock` automatically handles cross-platform timezone resolution:

| Platform | Timezone ID |
|----------|-------------|
| Linux/Mac | `Asia/Tehran` |
| Windows | `Iran Standard Time` |

Both are handled automatically with fallback.

## How to Add a Timestamp Field (Checklist)

When adding a new timestamp field to an entity or API:

1. **Use `DateTimeOffset`** - Prefer over `DateTime` for new fields
2. **Name with `Utc` suffix** - e.g., `CreatedAtUtc`, `ModifiedAtUtc`
3. **Database default** - Use `SYSUTCDATETIME()` for SQL Server
4. **EF Configuration** - Add `.HasDefaultValueSql("SYSUTCDATETIME()")`
5. **Set in constructor** - Use `DateTime.UtcNow` or `DateTimeOffset.UtcNow`
6. **Mark legacy obsolete** - If replacing existing field

Example:
```csharp
// Entity
public class MyEntity
{
    [Required]
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    // Legacy - mark obsolete when replacing
    [Obsolete("Use CreatedAtUtc instead")]
    public DateTime CreatedAt { get; set; }
}

// EF Configuration
builder.Property(e => e.CreatedAtUtc)
    .HasDefaultValueSql("SYSUTCDATETIME()")
    .IsRequired();
```

## How to Parse Timestamps from External APIs (Checklist)

When integrating with external APIs:

1. **Document the timezone** - Comment what timezone the API uses
2. **Use TimeGuards** - Validate/convert at the boundary
3. **Prefer DateTimeOffset** - In the DTO if the API provides offset
4. **Convert to UTC immediately** - Before any storage or comparison
5. **Handle missing offset** - Explicitly, don't assume

Example:
```csharp
// API client response handling
public class TokenResponse
{
    // API documentation: This field is in Tehran local time
    public DateTime? ExpireDate { get; set; }
}

public DateTimeOffset GetExpiryUtc(TokenResponse response)
{
    if (response.ExpireDate == null)
    {
        // Conservative fallback for missing data
        return DateTimeOffset.UtcNow.AddHours(1);
    }

    // API is documented as Tehran local time
    return DateTimeUtcConverter.EnsureUtc(response.ExpireDate.Value, _tehranZone);
}
```

## CI/CD Requirements

The following tests MUST pass in every PR:

1. `SolutionTimePolicyGuardrailTests` - No banned API usage
2. `TimeGuardsTests` - Runtime guards work correctly
3. `TimePolicyJsonConverterTests` - JSON serialization is correct
4. `AppClockTests` - Timezone conversions are deterministic
5. `DateTimeUtcConverterTests` - Fail-fast works for Unspecified

Add this to your CI pipeline:
```yaml
- name: Run Time Policy Tests
  run: dotnet test --filter "FullyQualifiedName~TimePolicy|FullyQualifiedName~TimeGuards|FullyQualifiedName~AppClock"
```

## Database Migrations for UTC Normalization

### SnappShopProduct.InsertDateTimeUtc

The `SnappShopProduct` entity now uses `InsertDateTimeUtc` for UTC timestamps:

- **Migration**: `20260101120000_AddSnappShopProductInsertDateTimeUtc`
- **New column**: `InsertDateTimeUtc` (datetime2, NOT NULL, default `SYSUTCDATETIME()`)
- **Legacy column**: `InsertDateTime` is marked `[Obsolete]` and will be removed in a future release

**Usage:**

```csharp
// Preferred - use InsertDateTimeUtc
DateTime crawledAt = snappShopProduct.InsertDateTimeUtc;

// Legacy (deprecated, triggers CS0618 warning)
DateTime legacyTime = snappShopProduct.InsertDateTime;
```

**Migration notes:**
- Existing rows are backfilled: `InsertDateTimeUtc = InsertDateTime`
- Legacy `InsertDateTime` values may have been local time historically
- All new writes set `InsertDateTimeUtc` to UTC via constructor or DB default
