# VWare Time Policy - Complete Documentation

## Table of Contents

1. [Executive Summary](#1-executive-summary)
2. [Non-Negotiable Policy](#2-non-negotiable-policy)
3. [Architecture Overview](#3-architecture-overview)
4. [Configuration](#4-configuration)
5. [Implementation Timeline](#5-implementation-timeline)
6. [Critical Hotspots](#6-critical-hotspots)
7. [Developer Guide](#7-developer-guide)
8. [Enforcement & Tooling](#8-enforcement--tooling)
9. [Troubleshooting](#9-troubleshooting)
10. [Change Log / Fix Summary](#10-change-log--fix-summary)
11. [Appendix](#11-appendix)

---

## 1. Executive Summary

### Problem Statement

The VWare platform historically suffered from timezone-related bugs caused by:

- **Timezone Drift**: Code using `DateTime.Now` or `DateTimeOffset.Now` produced different results depending on which server executed it (development machine in Tehran vs cloud server in UTC).
- **Local Server Time**: Timestamps stored without explicit timezone information became ambiguous when read on different machines.
- **Persian Calendar Output**: Use of `.ToFa()` for user-facing dates created inconsistency between internal Gregorian logic and displayed Persian calendar dates.
- **Ambiguous Timestamps**: `DateTimeKind.Unspecified` values from database reads and API responses silently assumed incorrect timezones.

### Final Outcome

The Time Policy system now enforces:

| Layer | Policy |
|-------|--------|
| Storage | UTC only (`DateTimeOffset` preferred; `DateTime` must have `Kind=Utc`) |
| Business Logic | All computations use UTC; Tehran timezone derived only via `IAppClock` |
| User-Facing Output | Gregorian calendar only; formatted via `IAppClock.FormatTehran()` |
| Enforcement | Compile-time (Banned API Analyzer) + Runtime (TimeGuards) + Test-time (Guardrails) |

### Bugs This Prevents

| Bug Category | Example Scenario | How Policy Prevents It |
|--------------|------------------|------------------------|
| Wrong Discount Windows | Special price starts at midnight Tehran but code uses UTC midnight, causing 3.5-hour pricing errors | `IAppClock.TehranNow` provides correct Tehran time; discount dates formatted with Tehran offset |
| Wrong Day Boundary | Crawler runs at 23:30 UTC, logs show "next day" because server is in local time | All logs use `DateTimeOffset.UtcNow`; display via `FormatTehran()` |
| Inconsistent DB History | `InsertDateTime` column has mix of UTC and local times from different servers | New `InsertDateTimeUtc` column with `SYSUTCDATETIME()` default |
| Auth Token Expiry | Tapsi token expires early because expiry comparison mixed timezones | `TimeGuards.FromApiResponse()` normalizes to UTC before comparison |
| Sheet Title Mismatch | Google Sheet title shows Persian date but internal filename uses Gregorian | `.ToFa()` banned; all formatting uses `IAppClock.FormatTehran()` with Gregorian |

---

## 2. Non-Negotiable Policy

### Core Rules

1. **Storage: UTC Only**
   - All persistent timestamps (database, files, logs, caches) must be in UTC.
   - Prefer `DateTimeOffset` over `DateTime` for new fields.
   - If using `DateTime`, it must have `Kind = DateTimeKind.Utc`.

2. **Business/Display: Tehran via IAppClock Only**
   - Never compute Tehran time manually with `TimeSpan.FromHours(3.5)`.
   - Always use `IAppClock.TehranNow` or `IAppClock.ToTehran(utcTime)`.
   - The business timezone is configured, not hardcoded.

3. **User-Facing Output: Gregorian Only**
   - No `.ToFa()` conversions anywhere in the codebase.
   - Use `IAppClock.FormatTehran(dto, "yyyy-MM-dd HH:mm:ss")` for formatted output.
   - Output uses Arabic numerals (0-9), not Persian numerals.

4. **Unspecified is Invalid: Fail-Fast**
   - `DateTimeKind.Unspecified` must throw an exception at external boundaries.
   - Legacy database reads may use `TimeGuards.AssumeUtcFromLegacyDb()` with explicit context.
   - Silent assumptions are forbidden; every assumption must be documented.

### Allowed vs Forbidden

| Allowed | Forbidden |
|---------|-----------|
| `DateTimeOffset.UtcNow` | `DateTime.Now` |
| `IAppClock.UtcNow` | `DateTimeOffset.Now` |
| `IAppClock.TehranNow` | `DateTime.Today` |
| `IAppClock.FormatTehran(dto, format)` | `.ToFa(...)` |
| `TimeGuards.ParseIso8601ToUtc(s, ctx)` | `DateTime.Parse(string)` |
| `IAppClock.BusinessTimeZone` | `TimeZoneInfo.Local` |
| `Stopwatch.StartNew()` for duration | `DateTime.Now - startTime` |
| `TimeGuards.AssumeUtcFromLegacyDb(dt, ctx)` | Implicit Unspecified handling |

---

## 3. Architecture Overview

### Components and Responsibilities

#### IAppClock / AppClock
- **Location**: `Client/VWare.Calculator.Service/Infrastructure/Time/`
- **Purpose**: Centralized time operations with configured business timezone
- **Key Members**:
  - `UtcNow`: Returns `DateTimeOffset` with zero offset
  - `TehranNow`: Returns current time in Tehran timezone
  - `ToTehran(DateTimeOffset)`: Converts any offset to Tehran
  - `FormatTehran(DateTimeOffset, string)`: Formats as Gregorian string in Tehran time
  - `TehranDate(DateTimeOffset, string)`: Date-only formatting
  - `BusinessTimeZone`: The configured `TimeZoneInfo`
- **Cross-Platform**: Handles both IANA (`Asia/Tehran`) and Windows (`Iran Standard Time`) timezone IDs with automatic fallback

#### TimeGuards
- **Location**: `Domains/Domains/Infrastructure/TimeGuards.cs`
- **Purpose**: Runtime validation at external boundaries (APIs, files, webhooks)
- **Key Methods**:
  - `RequireUtc(DateTimeOffset, context)`: Throws if offset is non-zero
  - `RequireUtc(DateTime, context)`: Throws if Kind is not Utc
  - `ParseIso8601ToUtc(string, context)`: Parses ISO 8601 with mandatory offset
  - `TryParseIso8601ToUtc(string?, context)`: Nullable-safe version
  - `ParseTehranDateToUtc(string, TimeZoneInfo, context)`: Date-only to UTC midnight
  - `AssumeUtcFromLegacyDb(DateTime, context)`: Explicit legacy assumption
  - `FromApiResponse(DateTimeOffset, context)`: Normalizes API response to UTC
  - `UtcNow()`: Static context UTC time for non-DI scenarios

#### JSON Converters
- **Location**: `Domains/Domains/Infrastructure/Json/`
- **Files**:
  - `StrictUtcDateTimeConverter.cs`: Rejects `Kind=Unspecified` on read/write
  - `StrictUtcDateTimeOffsetConverter.cs`: Normalizes to UTC, optional strict mode
  - `TimePolicyJsonOptions.cs`: Preconfigured `JsonSerializerOptions` (Strict/Lenient)
  - `TimePolicyNewtonsoftSettings.cs`: Equivalent for Newtonsoft.Json
- **Modes**:
  - **Strict**: Throws for ambiguous timestamps (missing offset)
  - **Lenient**: Assumes UTC for backwards compatibility

#### DateTimeUtcConverter
- **Location**: `Services/Crawler/Base/DateTimeUtcConverter.cs`
- **Purpose**: Fail-fast conversion for crawler data
- **Behavior**: Throws `InvalidOperationException` for `Kind=Unspecified` unless source timezone is explicitly provided

#### Guardrail Tests
- **Location**: `Client/VWare.Calculator.Service.Tests/`
- **Files**:
  - `SolutionTimePolicyGuardrailTests.cs`: Scans codebase for forbidden patterns
  - `TimeGuardsTests.cs`: Unit tests for TimeGuards
  - `TimePolicyJsonConverterTests.cs`: Unit tests for JSON converters
  - `AppClockTests.cs`: Unit tests for IAppClock
  - `DateTimeNowGuardrailTests.cs`: Legacy Calculator-specific scan

#### Banned API Analyzer
- **Package**: `Microsoft.CodeAnalysis.BannedApiAnalyzers` v3.3.4
- **Configuration Files**:
  - `Directory.Build.props`: Adds analyzer to all projects
  - `.editorconfig`: Sets `RS0030` severity to `error`
  - `BannedSymbols.txt`: Lists all forbidden APIs with messages

### Data Flow Diagram

```
┌─────────────────────────────────────────────────────────────────────────────┐
│                              EXTERNAL INPUTS                                 │
│  (API Responses, Webhooks, CSV/Sheets, User Input, Vendor Timestamps)       │
└─────────────────────────────────────────────────────────────────────────────┘
                                      │
                                      ▼
┌─────────────────────────────────────────────────────────────────────────────┐
│                         BOUNDARY VALIDATION LAYER                            │
│                                                                              │
│  TimeGuards.ParseIso8601ToUtc()    │  TimeGuards.FromApiResponse()          │
│  TimeGuards.RequireUtc()           │  JSON Converters (Strict mode)         │
│  DateTimeUtcConverter.EnsureUtc()  │  TimeGuards.ParseTehranDateToUtc()     │
│                                                                              │
│  ❌ REJECT: Missing offset, Unspecified Kind, ambiguous formats             │
│  ✅ PASS: Valid UTC or offset that can be normalized                        │
└─────────────────────────────────────────────────────────────────────────────┘
                                      │
                                      ▼
┌─────────────────────────────────────────────────────────────────────────────┐
│                           INTERNAL UTC LAYER                                 │
│                                                                              │
│  • All business logic uses DateTimeOffset with Offset = TimeSpan.Zero       │
│  • Comparisons, arithmetic, storage — all in UTC                            │
│  • DateTimeOffset.UtcNow or IAppClock.UtcNow for current time               │
└─────────────────────────────────────────────────────────────────────────────┘
                                      │
                    ┌─────────────────┴─────────────────┐
                    ▼                                   ▼
┌───────────────────────────────────┐   ┌───────────────────────────────────┐
│           DATABASE                │   │         OUTPUT LAYER              │
│                                   │   │                                   │
│  • Columns: DateTimeOffset or     │   │  IAppClock.ToTehran(utc)          │
│    DateTime with SYSUTCDATETIME() │   │  IAppClock.FormatTehran(utc,fmt)  │
│  • InsertDateTimeUtc pattern      │   │  IAppClock.TehranDate(utc,fmt)    │
│  • Legacy: AssumeUtcFromLegacyDb  │   │                                   │
└───────────────────────────────────┘   │  → Logs, Sheets, UI, Reports      │
                                        │  → Always Gregorian, Tehran TZ    │
                                        └───────────────────────────────────┘
```

---

## 4. Configuration

### appsettings.json

```json
{
  "AppClock": {
    "BusinessTimeZone": "Asia/Tehran"
  }
}
```

### Supported Timezone Values

| Platform | Value | Notes |
|----------|-------|-------|
| Linux/Mac | `Asia/Tehran` | IANA identifier |
| Windows | `Iran Standard Time` | Windows identifier |
| Cross-platform | Either | AppClock attempts both with fallback |

### Fallback Behavior

1. AppClock first tries the configured value directly via `TimeZoneInfo.FindSystemTimeZoneById()`.
2. If not found and on Windows, it tries the IANA equivalent.
3. If not found and on Linux, it tries the Windows equivalent.
4. If still not found, constructor throws `TimeZoneNotFoundException` — fail-fast.

### Per-Environment Override

```json
// appsettings.Production.json
{
  "AppClock": {
    "BusinessTimeZone": "Asia/Tehran"
  }
}

// appsettings.Development.json (if testing UTC behavior)
{
  "AppClock": {
    "BusinessTimeZone": "UTC"
  }
}
```

### DI Registration

```csharp
// Program.cs or Startup.cs
services.Configure<AppClockOptions>(configuration.GetSection("AppClock"));
services.AddSingleton<IAppClock, AppClock>();
```

---

## 5. Implementation Timeline

### Step 1: Central Clock Infrastructure

**Goal**: Establish `IAppClock` as the single source of truth for time operations.

**Changes**:
- Created `IAppClock` interface and `AppClock` implementation
- Fixed SnappShop special price discount window formatting
- Added `InsertDateTime` UTC handling stopgap in crawler sinks
- Configured business timezone via `AppClockOptions`

**Key Files**:
- `Client/VWare.Calculator.Service/Infrastructure/Time/IAppClock.cs`
- `Client/VWare.Calculator.Service/Infrastructure/Time/AppClock.cs`
- `Client/VWare.Calculator.Service/Infrastructure/Time/AppClockOptions.cs`

### Step 2: Gregorian Output & Duration Measurement

**Goal**: Remove Persian calendar output and fix duration measurement.

**Changes**:
- Replaced all `.ToFa()` calls with `IAppClock.FormatTehran()`
- Migrated duration tracking from `DateTime.Now - start` to `Stopwatch`
- Updated Google Sheet title generation to use Gregorian format
- Fixed log timestamp formatting

**Before**:
```csharp
string title = $"{DateTime.Now.ToFa("yyyy-MM-dd")}_{DateTime.Now:HH-mm-ss}";
```

**After**:
```csharp
string title = _clock.FormatTehran(_clock.TehranNow, "yyyy-MM-dd_HH-mm-ss");
```

### Step 3: Solution-Wide Enforcement

**Goal**: Prevent regressions with static analysis and runtime guards.

**Changes**:
- Created `TimeGuards` utility class
- Added `DateTimeUtcConverter.EnsureUtc()` fail-fast for Unspecified
- Fixed Tapsi token expiry with UTC normalization + 1-hour fallback
- Created `SolutionTimePolicyGuardrailTests` to scan codebase
- Wrote initial `docs/TimePolicy.md`

**Key Files**:
- `Domains/Domains/Infrastructure/TimeGuards.cs`
- `Services/Crawler/Base/DateTimeUtcConverter.cs`
- `Client/VWare.Calculator.Service.Tests/SolutionTimePolicyGuardrailTests.cs`

### Step 4: Database Migration for InsertDateTimeUtc

**Goal**: Add proper UTC timestamp column to SnappShopProduct.

**Changes**:
- Added `InsertDateTimeUtc` column with `SYSUTCDATETIME()` default
- Marked legacy `InsertDateTime` as `[Obsolete]`
- Backfill strategy: `InsertDateTimeUtc = InsertDateTime` for existing rows
- Updated EF configuration with `.HasDefaultValueSql("SYSUTCDATETIME()")`

**Migration**: `20260101120000_AddSnappShopProductInsertDateTimeUtc`

**Future Cleanup**: Once all code uses `InsertDateTimeUtc`, the obsolete `InsertDateTime` property and column can be dropped.

### Step 5: Banned API Analyzer Integration

**Goal**: Fail the build for forbidden API usage.

**Changes**:
- Added `Microsoft.CodeAnalysis.BannedApiAnalyzers` package via `Directory.Build.props`
- Created `BannedSymbols.txt` with all forbidden APIs
- Set `RS0030` to error severity in `.editorconfig`
- Fixed 23 violations across the codebase

---

## 6. Critical Hotspots

### SnappShop Discount Window Formatting

**Before** (Bug: Persian calendar caused parsing issues):
```csharp
DiscountStartDate = $"{DateTime.Now.ToFa("yyyy")}/{DateTime.Now.ToFa("MM")}/01";
```

**After** (Fixed: Gregorian format in Tehran timezone):
```csharp
var tehran = _clock.TehranNow;
DiscountStartDate = $"{tehran.Year:0000}/{tehran.Month:00}/01";
```

### Google Sheet Titles and Log Timestamps

**Before** (Bug: Mixed Persian/Gregorian, server-dependent):
```csharp
Console.WriteLine($"Start at {DateTime.Now.ToFa("yyyy-MM-dd")} {DateTime.Now:HH:mm:ss}");
```

**After** (Fixed: Consistent Gregorian in Tehran time):
```csharp
Console.WriteLine($"Start at {_clock.FormatTehran(_clock.TehranNow, "yyyy-MM-dd HH:mm:ss")}");
```

### Crawler Sinks EnsureUtc Change

**Location**: `Services/Crawler/Base/DateTimeUtcConverter.cs`

**Behavior Change**: Previously, `Unspecified` Kind was silently treated as UTC. Now it throws:

```csharp
public static DateTimeOffset EnsureUtc(DateTime dateTime)
{
    return dateTime.Kind switch
    {
        DateTimeKind.Utc => new DateTimeOffset(dateTime, TimeSpan.Zero),
        DateTimeKind.Local => new DateTimeOffset(dateTime.ToUniversalTime(), TimeSpan.Zero),
        _ => throw new InvalidOperationException(
            $"Cannot convert DateTime with Kind=Unspecified to UTC. " +
            $"Value: {dateTime}. Specify Kind or use overload with explicit timezone.")
    };
}
```

**When This Throws**: If a vendor API returns timestamps without timezone info and the parsing produces `Unspecified`, the crawler will fail-fast rather than silently assume UTC.

**Fix**: Use the overload with explicit timezone if you know the source:
```csharp
var dto = DateTimeUtcConverter.EnsureUtc(dateTime, tehranTimeZone);
```

### Tapsi Token Expiry

**Before** (Bug: Mixed timezone comparison could cause early expiry):
```csharp
if (tokenResponse.ExpireDate <= DateTime.Now.AddDays(1))
{
    // Refresh token
}
```

**After** (Fixed: UTC normalization with conservative fallback):
```csharp
var expiryUtc = tokenResponse.ExpireDate.HasValue
    ? TimeGuards.FromApiResponse(tokenResponse.ExpireDate.Value, "TapsiShop.TokenExpiry")
    : DateTimeOffset.UtcNow.AddHours(1); // Conservative fallback

if (expiryUtc <= DateTimeOffset.UtcNow.AddDays(1))
{
    // Refresh token
}
```

---

## 7. Developer Guide

### How to Get the Current Time

```csharp
// For UTC timestamps (storage, logging, APIs, comparisons)
var utcNow = DateTimeOffset.UtcNow;
// or via DI:
var utcNow = _clock.UtcNow;

// For Tehran business time (display, user-facing)
var tehranNow = _clock.TehranNow;

// In static contexts without DI
var utcNow = TimeGuards.UtcNow();
```

### How to Format a Timestamp for Logs/Sheets/UI

```csharp
// Full date-time
string formatted = _clock.FormatTehran(utcTimestamp, "yyyy-MM-dd HH:mm:ss");

// Date only
string dateOnly = _clock.TehranDate(utcTimestamp, "yyyy-MM-dd");

// Custom format for filenames
string filename = _clock.FormatTehran(_clock.TehranNow, "yyyyMMdd_HHmmss");
```

### How to Parse Timestamps from an API Response

```csharp
// If the API returns ISO 8601 with offset (e.g., "2024-01-15T14:00:00+03:30")
var utc = TimeGuards.ParseIso8601ToUtc(apiResponse.Timestamp, "VendorApi.CreatedAt");

// If the API returns DateTimeOffset directly
var utc = TimeGuards.FromApiResponse(apiResponse.ExpireDate, "VendorApi.ExpireDate");

// If the timestamp might be null
var utc = TimeGuards.TryParseIso8601ToUtc(apiResponse.OptionalDate, "VendorApi.OptionalDate");
```

### How to Handle Date-Only Fields

```csharp
// Parse a date string (e.g., "2024-01-15") as midnight Tehran -> UTC
var tehranZone = _clock.BusinessTimeZone;
var utcMidnight = TimeGuards.ParseTehranDateToUtc("2024-01-15", tehranZone, "Discount.StartDate");

// Note: 2024-01-15 00:00 Tehran = 2024-01-14 20:30 UTC
```

### How to Store Timestamps in DB

**For new columns**:
```csharp
// Entity
public class MyEntity
{
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}

// EF Configuration
builder.Property(e => e.CreatedAtUtc)
    .HasDefaultValueSql("SYSUTCDATETIME()")
    .IsRequired();
```

**For existing columns with legacy data**:
```csharp
// Read with explicit assumption
var createdAt = TimeGuards.AssumeUtcFromLegacyDb(entity.InsertDateTime, "Product.InsertDateTime");
```

### How to Measure Duration

```csharp
// Correct: Use Stopwatch
var stopwatch = System.Diagnostics.Stopwatch.StartNew();
// ... do work ...
stopwatch.Stop();
_logger.Information("Operation took {Duration}", stopwatch.Elapsed);

// Wrong: Don't use DateTime subtraction
// var duration = DateTime.Now - startTime; // BANNED
```

### How to Write Tests for Time Logic

```csharp
// Option 1: Use fixed timestamps
var fixedTime = new DateTimeOffset(2024, 1, 15, 10, 30, 0, TimeSpan.Zero);
var result = _clock.ToTehran(fixedTime);
result.Hour.Should().Be(14); // 10:00 UTC + 03:30 = 13:30 Tehran (14:00 with DST consideration)

// Option 2: Create a test clock implementation
public class TestAppClock : IAppClock
{
    private readonly DateTimeOffset _fixedUtcNow;
    public TestAppClock(DateTimeOffset fixedUtcNow) => _fixedUtcNow = fixedUtcNow;
    public DateTimeOffset UtcNow => _fixedUtcNow;
    // ... other members
}

// Option 3: Test relative behavior
var before = DateTimeOffset.UtcNow;
var result = _clock.UtcNow;
var after = DateTimeOffset.UtcNow;
result.Should().BeOnOrAfter(before).And.BeOnOrBefore(after);
```

---

## 8. Enforcement & Tooling

### Compile-Time: Banned API Analyzer

The solution uses `Microsoft.CodeAnalysis.BannedApiAnalyzers` to fail the build for forbidden APIs.

#### Configuration Files

**Directory.Build.props** (solution root):
```xml
<Project>
  <ItemGroup>
    <PackageReference Include="Microsoft.CodeAnalysis.BannedApiAnalyzers" Version="3.3.4">
      <PrivateAssets>all</PrivateAssets>
      <IncludeAssets>runtime; build; native; contentfiles; analyzers</IncludeAssets>
    </PackageReference>
    <AdditionalFiles Include="$(MSBuildThisFileDirectory)BannedSymbols.txt" />
  </ItemGroup>
</Project>
```

**.editorconfig** (solution root):
```ini
[*.cs]
dotnet_diagnostic.RS0030.severity = error
```

**BannedSymbols.txt** (solution root):
```
P:System.DateTime.Now; Use DateTimeOffset.UtcNow or IAppClock.UtcNow instead. DateTime.Now depends on server timezone. See docs/TimePolicy.md
P:System.DateTime.Today; Use DateTimeOffset.UtcNow.Date or IAppClock.TehranNow.Date instead. DateTime.Today depends on server timezone. See docs/TimePolicy.md
P:System.DateTimeOffset.Now; Use DateTimeOffset.UtcNow instead. DateTimeOffset.Now depends on server timezone. See docs/TimePolicy.md
M:System.DateTime.Parse(System.String); Use TimeGuards.ParseIso8601ToUtc() or specify DateTimeStyles.RoundtripKind. See docs/TimePolicy.md
P:System.TimeZoneInfo.Local; Use explicit timezone (IAppClock.BusinessTimeZone or TimeZoneInfo.Utc). See docs/TimePolicy.md
```

#### Banned APIs Summary

| Banned API | Error Code | Use Instead |
|------------|------------|-------------|
| `DateTime.Now` | RS0030 | `DateTimeOffset.UtcNow` or `IAppClock.UtcNow` |
| `DateTime.Today` | RS0030 | `DateTimeOffset.UtcNow.Date` or `IAppClock.TehranNow.Date` |
| `DateTimeOffset.Now` | RS0030 | `DateTimeOffset.UtcNow` |
| `DateTime.Parse(string)` | RS0030 | `TimeGuards.ParseIso8601ToUtc()` |
| `TimeZoneInfo.Local` | RS0030 | `IAppClock.BusinessTimeZone` or explicit TZ |

### Test-Time: Guardrail Tests

**Location**: `Client/VWare.Calculator.Service.Tests/SolutionTimePolicyGuardrailTests.cs`

**Scanned Directories**:
- `Client/`
- `Services/`
- `Viravin.*/`
- `Domains/`

**Patterns Detected**:
- `DateTime.Now` (but not `DateTime.UtcNow`)
- `DateTimeOffset.Now` (but not `DateTimeOffset.UtcNow`)
- `DateTime.Today`
- `.ToFa(` (Persian calendar conversion)
- `TimeZoneInfo.Local`
- `DateTime.Parse(string)` without DateTimeStyles

**Excluded**:
- `bin/`, `obj/`, `.vs/` directories
- `*.Tests.cs`, `*GuardrailTests.cs` files
- `.Designer.cs`, `.g.cs`, `.generated.cs` files
- Whitelisted legacy files (documented in test)

### Runtime: Fail-Fast Exceptions

All TimeGuards methods throw with a consistent format:

```
[TimePolicy] {context}: {message}. Value: '{value}'. See docs/TimePolicy.md
```

Example:
```
[TimePolicy] TapsiShop.TokenExpiry: Expected UTC (offset 00:00) but got offset 03:30. Value: '2024-01-15T14:00:00+03:30'. See docs/TimePolicy.md
```

The context parameter should identify the data source:
- `Webhook.CreatedAt`
- `SnappShop.ProductInsertTime`
- `Sheet.CrawledAt`

### CI Recommendation

Add these steps to your CI pipeline:

```yaml
# Build (fails on RS0030 errors)
- name: Build
  run: dotnet build --configuration Release

# Run all time policy tests
- name: Time Policy Tests
  run: dotnet test --filter "FullyQualifiedName~TimePolicy|FullyQualifiedName~TimeGuards|FullyQualifiedName~AppClock"

# Run guardrail scans only (faster)
- name: Time Policy Guardrails
  run: dotnet test --filter "FullyQualifiedName~TimePolicyGuardrail"
```

---

## 9. Troubleshooting

### When You See [TimePolicy] Exceptions

#### Step 1: Identify the Context

The error message includes a context string that identifies where the timestamp came from:

```
[TimePolicy] VendorApi.ExpireDate: ...
```

Look for the code that calls TimeGuards with this context.

#### Step 2: Capture the Offending Value

The error includes the actual value:

```
Value: '2024-01-15T14:00:00'
```

Examine whether it has:
- A `Z` suffix (UTC)
- An offset like `+03:30`
- No timezone indicator (ambiguous)

#### Step 3: Decision Matrix

| Value Format | Kind | Action |
|--------------|------|--------|
| `2024-01-15T10:00:00Z` | UTC | Valid, should pass |
| `2024-01-15T10:00:00+03:30` | Offset | Valid, normalized to UTC |
| `2024-01-15T10:00:00` | Unspecified | **Error** - Fix at source or use explicit handling |
| DateTime with `Kind=Local` | Local | **Error** - Convert to UTC before passing |
| DateTime with `Kind=Unspecified` | Unspecified | **Error** - Use `AssumeUtcFromLegacyDb` if legacy |

#### Step 4: Determine Source and Fix

| Source | Fix |
|--------|-----|
| External API | Contact vendor or use lenient parsing with documented assumption |
| CSV/Sheet import | Ensure source includes timezone; parse with `ParseTehranDateToUtc` for date-only |
| Database (legacy) | Use `AssumeUtcFromLegacyDb` with explicit context |
| JSON deserialization | Use `TimePolicyJsonOptions.Lenient` for backwards compatibility |

### Common Failure Modes and Fixes

#### ISO String Missing Offset

**Error**:
```
[TimePolicy] Sheet.CrawledAt: ISO 8601 string lacks explicit timezone offset.
Value: '2024-01-15T10:30:00'
```

**Fix**: The source data must include timezone. If you control the source, add `Z` for UTC or the appropriate offset. If you cannot change the source:

```csharp
// If you KNOW it's Tehran local time
var tehranZone = _clock.BusinessTimeZone;
if (DateTime.TryParse(value, out var dt))
{
    var dto = new DateTimeOffset(dt, tehranZone.GetUtcOffset(dt));
    var utc = dto.ToUniversalTime();
}
```

#### DateTimeKind.Unspecified from Parsing

**Error**:
```
Cannot convert DateTime with Kind=Unspecified to UTC.
```

**Fix**: This usually means `DateTime.Parse()` was used without specifying `DateTimeStyles.RoundtripKind`. Replace with:

```csharp
var dto = TimeGuards.ParseIso8601ToUtc(value, "Source.Field");
```

Or if using direct parsing:

```csharp
var dt = DateTime.Parse(value, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind);
```

#### Vendor API Changed Format

**Symptom**: Parsing that previously worked now throws.

**Investigation**:
1. Log the raw API response
2. Compare current format to expected format
3. Check if vendor documentation mentions format changes

**Fix**: Update parsing logic to handle new format, or contact vendor.

#### Local Dev Environment TZ Missing

**Error**:
```
System.TimeZoneNotFoundException: The time zone ID 'Asia/Tehran' was not found on the local computer.
```

**Fix (Windows)**:
- Use `Iran Standard Time` instead
- Or install ICU libraries for IANA support

**Fix (Linux/Docker)**:
- Ensure `tzdata` package is installed
- Set `TZ=Asia/Tehran` environment variable

### Runbook Integration

For incident response procedures, see `docs/TimePolicy_Runbook.md` (if exists) or follow:

1. **Immediate**: Identify affected data (logs, DB queries)
2. **Containment**: If writing bad timestamps, stop the affected service
3. **Analysis**: Use error context to trace to source
4. **Fix**: Apply appropriate TimeGuards method or data correction
5. **Verification**: Run time policy tests, check sample data
6. **Prevention**: Add test case for the specific failure mode

---

## 10. Change Log / Fix Summary

### Banned API Analyzer Cleanup (23 Violations Fixed)

After enabling the Banned API Analyzer with `RS0030` as error, 23 violations were identified and fixed across the codebase.

| File | Violation | Fix Applied |
|------|-----------|-------------|
| `GiliX.Common/Utility.cs` | `DateTime.Now` property | Changed to `DateTimeOffset.UtcNow.DateTime`; old property marked `[Obsolete]` |
| `Test/SnappShopSellers/Program.cs` | `DateTime.Now` (2x) for duration | Replaced with `Stopwatch` |
| `VWare.Dashboard/Program.cs` | `DateTime.Now` in health endpoint | Changed to `DateTimeOffset.UtcNow` |
| `VWare.Dashboard/Controllers/DashboardController.cs` | `Array.Reverse()` void return | Fixed LINQ usage (unrelated bug found during review) |
| `Test/TestSnappShopAdmin/Program.cs` | `DateTime.Now` for filename | Changed to `DateTimeOffset.UtcNow` formatting |
| `Client/VWare.TelegramBot.Sevice/Cache/CacheService.cs` | `DateTimeOffset.Now` | Changed to `DateTimeOffset.UtcNow` |
| `Client/VWare.TelegramBot.Sevice/Handlers/UpdateHandler.cs` | `DateTimeOffset.Now` | Changed to `DateTimeOffset.UtcNow` |
| `Services/Crawler/Providers/ZitroProvider.cs` | `DateTime.Now` for crawled timestamp | Changed to `DateTimeOffset.UtcNow` |
| `Viravin.Calculator/Infrastructure/Price.cs` | `DateTimeOffset.Now` (2x) | Changed to `DateTimeOffset.UtcNow` |
| `Viravin.Calculator/Cache/CacheService.cs` | `DateTimeOffset.Now` | Changed to `DateTimeOffset.UtcNow` |
| `Viravin.Calculator/Cache/CacheManager.cs` | `DateTimeOffset.Now` | Changed to `DateTimeOffset.UtcNow` |
| `Client/Viravin.TapsiShop.Service/Worker.cs` | `DateTimeOffset.Now` | Changed to `DateTimeOffset.UtcNow` |
| `Client/Viravin.TapsiShop.Service/Cache/CacheService.cs` | `DateTimeOffset.Now` | Changed to `DateTimeOffset.UtcNow` |
| `Client/VWare.Calculator.Service/Infrastructure/Core.cs` | `DateTimeOffset.Now` | Changed to `DateTimeOffset.UtcNow` |
| `Client/VWare.Calculator.Service/Cache/CacheService.cs` | `DateTimeOffset.Now` | Changed to `DateTimeOffset.UtcNow` |
| `Client/VWare.Calculator.Service/Cache/CacheManager.cs` | `DateTimeOffset.Now` | Changed to `DateTimeOffset.UtcNow` |
| `Client/VWare.Calculator.Service/Infrastructure/Price.cs` | `DateTimeOffset.Now` (2x) | Changed to `DateTimeOffset.UtcNow` |
| `Test/TestConsoleApp/Program.cs` | `DateTime.Now` (4x) for duration | Replaced with `Stopwatch` |

### Current Status

- **RS0030 Errors**: 0 remaining
- **Build Status**: Succeeds (only unrelated package version warnings)
- **Time Policy Tests**: 71 passing

### Test Suite Status

| Test Class | Tests | Status |
|------------|-------|--------|
| `AppClockTests` | 16 | Passing |
| `TimeGuardsTests` | 25 | Passing |
| `TimePolicyJsonConverterTests` | 16 | Passing |
| `SolutionTimePolicyGuardrailTests` | 6 | Passing |
| `DateTimeNowGuardrailTests` | 2 | Passing |
| Other time-related | 6 | Passing |
| **Total** | **71** | **Passing** |

---

## 11. Appendix

### Command Quickstart

```bash
# Build solution (fails on RS0030 errors)
dotnet build

# Run all time policy tests
dotnet test --filter "FullyQualifiedName~TimePolicy|FullyQualifiedName~TimeGuards|FullyQualifiedName~AppClock"

# Run just guardrail scans (faster)
dotnet test --filter "FullyQualifiedName~TimePolicyGuardrail"

# Apply EF migration for InsertDateTimeUtc
dotnet ef database update --project Domains/Persistence --startup-project Client/VWare.Calculator.Service

# Generate SQL script for migration
dotnet ef migrations script --project Domains/Persistence --startup-project Client/VWare.Calculator.Service -o migration.sql
```

### Glossary

| Term | Definition |
|------|------------|
| **UTC** | Coordinated Universal Time. The global time standard with zero offset. All internal timestamps should be UTC. |
| **Offset** | The difference from UTC, expressed as `+HH:MM` or `-HH:MM`. Tehran is `+03:30` (standard time). |
| **DateTimeKind** | An enum (`Utc`, `Local`, `Unspecified`) indicating how a `DateTime` value should be interpreted. `Unspecified` is the most dangerous as it's ambiguous. |
| **IANA Timezone ID** | The cross-platform timezone identifier format (e.g., `Asia/Tehran`). Used on Linux, macOS, and modern Windows with ICU. |
| **Windows Timezone ID** | The Windows-specific timezone identifier format (e.g., `Iran Standard Time`). |
| **Gregorian Calendar** | The standard civil calendar used worldwide. This is the only calendar allowed in VWare output. |
| **Persian Calendar (Jalali)** | The solar calendar used in Iran. Converted via `.ToFa()` which is now banned. |
| **ISO 8601** | The international standard for date/time string representation. Example: `2024-01-15T10:30:00+03:30`. Must include timezone offset for VWare parsing. |
| **Fail-Fast** | A design principle where errors are detected and reported immediately rather than allowing corrupt data to propagate. |
| **RS0030** | The Roslyn analyzer diagnostic code for "banned API usage". Configured as error severity. |
| **Guardrail Test** | An automated test that scans source code for forbidden patterns, providing a second layer of defense after the compiler. |

### File Reference

| Component | Path |
|-----------|------|
| IAppClock interface | `Client/VWare.Calculator.Service/Infrastructure/Time/IAppClock.cs` |
| AppClock implementation | `Client/VWare.Calculator.Service/Infrastructure/Time/AppClock.cs` |
| AppClockOptions | `Client/VWare.Calculator.Service/Infrastructure/Time/AppClockOptions.cs` |
| TimeGuards | `Domains/Domains/Infrastructure/TimeGuards.cs` |
| JSON Converters | `Domains/Domains/Infrastructure/Json/*.cs` |
| DateTimeUtcConverter | `Services/Crawler/Base/DateTimeUtcConverter.cs` |
| Banned Symbols | `BannedSymbols.txt` (solution root) |
| Directory Build Props | `Directory.Build.props` (solution root) |
| Editor Config | `.editorconfig` (solution root) |
| Guardrail Tests | `Client/VWare.Calculator.Service.Tests/SolutionTimePolicyGuardrailTests.cs` |
| TimeGuards Tests | `Client/VWare.Calculator.Service.Tests/TimeGuardsTests.cs` |
| JSON Converter Tests | `Client/VWare.Calculator.Service.Tests/TimePolicyJsonConverterTests.cs` |
| AppClock Tests | `Client/VWare.Calculator.Service.Tests/AppClockTests.cs` |
| TimePolicy Doc (short) | `docs/TimePolicy.md` |
| TimePolicy Doc (complete) | `docs/TimePolicy_Complete.md` (this file) |

---

*Document Version: 1.0*
*Last Updated: 2026-01-01*
*Applies to: VWare Solution - All Services*
