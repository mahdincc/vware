Request

{
  `path`: `D:/Games/V Ware/codex/VWare/CLAUDE_TASK.md`,
  `content`: `# VWare Calculator Service - Major Improvements Implementation

**Status: COMPLETED (2026-02-01) - All 7 Gates PASS - 106 SUCCESS verified**

## 🎯 Mission Overview

You are implementing THREE major improvements to the VWare Calculator service:

1. **Auto-trigger Crawler** - Calculator automatically runs Crawler when prices are stale
2. **Smart Inventory Reset** - Only reset products that lost their prices, not ALL products
3. **Success Tracking** - Track which products were successfully priced in DB

**CRITICAL: Follow ALL gates in order. Do NOT skip any gate. Each gate has verification steps.**

---

## 📚 Required Reading (Do This First!)

Before writing ANY code, read and understand these files:

```
MUST READ:
- Client/VWare.Calculator.Service/Infrastructure/Core.cs (main flow, inventory reset)
- Client/VWare.Calculator.Service/Infrastructure/Price.cs (freshness check)
- Client/VWare.Calculator.Service/Infrastructure/SupplierOfferReader.cs (GetRecentShopsFromNewSchemaAsync)
- Client/VWare.Calculator.Service/appsettings.json (current config structure)
- Domains/Persistence/ApplicationDbContext.cs (how to add DbSet)
- Domains/Domains/ (entity examples)
```

---

## 🚧 GATE 1: Database Schema - Success Tracking Table

### 1.1 Create Entity

Create file: `Domains/Domains/CalculatorSuccessTracking.cs`

```csharp
using System;

namespace Domains
{
    /// <summary>
    /// Tracks which SnappShop products were successfully priced in Calculator runs.
    /// Used for incremental inventory reset - only reset products that lost prices.
    /// </summary>
    public class CalculatorSuccessTracking
    {
        public long Id { get; set; }
        
        /// <summary>
        /// SnappShop ProductId (e.g., \"zzm4Yl\")
        /// </summary>
        public string SnappShopProductId { get; set; } = string.Empty;
        
        /// <summary>
        /// When this product was last successfully priced
        /// </summary>
        public DateTime LastSuccessAtUtc { get; set; }
        
        /// <summary>
        /// The price that was set
        /// </summary>
        public decimal? LastPrice { get; set; }
        
        /// <summary>
        /// Which supplier provided the best price
        /// </summary>
        public string? LastSupplierKey { get; set; }
        
        /// <summary>
        /// Calculator run ID for traceability
        /// </summary>
        public Guid? CalculatorRunId { get; set; }
    }
}
```

### 1.2 Create EF Configuration

Create file: `Domains/Persistence/Configurations/CalculatorSuccessTrackingConfiguration.cs`

```csharp
using Domains;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Application.Persistence.Configurations
{
    public class CalculatorSuccessTrackingConfiguration : IEntityTypeConfiguration<CalculatorSuccessTracking>
    {
        public void Configure(EntityTypeBuilder<CalculatorSuccessTracking> builder)
        {
            builder.ToTable(\"CalculatorSuccessTracking\");
            
            builder.HasKey(e => e.Id);
            
            builder.Property(e => e.Id)
                .UseIdentityColumn();
            
            builder.Property(e => e.SnappShopProductId)
                .IsRequired()
                .HasMaxLength(50);
            
            builder.Property(e => e.LastSupplierKey)
                .HasMaxLength(50);
            
            // Unique index on SnappShopProductId - only one tracking record per product
            builder.HasIndex(e => e.SnappShopProductId)
                .IsUnique()
                .HasDatabaseName(\"UX_CalculatorSuccessTracking_SnappShopProductId\");
            
            // Index for cleanup queries
            builder.HasIndex(e => e.LastSuccessAtUtc)
                .HasDatabaseName(\"IX_CalculatorSuccessTracking_LastSuccessAtUtc\");
        }
    }
}
```

### 1.3 Update ApplicationDbContext

Add to `Domains/Persistence/ApplicationDbContext.cs`:

```csharp
public DbSet<CalculatorSuccessTracking> CalculatorSuccessTracking { get; set; }
```

And in `OnModelCreating`:
```csharp
modelBuilder.ApplyConfiguration(new CalculatorSuccessTrackingConfiguration());
```

### 1.4 Generate Migration

```bash
cd Domains
dotnet ef migrations add AddCalculatorSuccessTracking --startup-project ../Client/VWare.Calculator.Service
```

### 1.5 Apply Migration

```bash
dotnet ef database update --startup-project ../Client/VWare.Calculator.Service
```

### ✅ GATE 1 VERIFICATION

Run these checks before proceeding:

```bash
# 1. Build must succeed
cd Client/VWare.Calculator.Service
dotnet build

# 2. Verify table exists
sqlcmd -S localhost -d VWareCrawlerDB -Q \"SELECT TABLE_NAME FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_NAME = 'CalculatorSuccessTracking'\"
# Expected: CalculatorSuccessTracking

# 3. Verify columns
sqlcmd -S localhost -d VWareCrawlerDB -Q \"SELECT COLUMN_NAME FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = 'CalculatorSuccessTracking'\"
# Expected: Id, SnappShopProductId, LastSuccessAtUtc, LastPrice, LastSupplierKey, CalculatorRunId
```

**STOP HERE if any verification fails. Fix before continuing.**

---

## 🚧 GATE 2: Success Tracker Service

### 2.1 Create SuccessTracker

Create file: `Client/VWare.Calculator.Service/Infrastructure/SuccessTracker.cs`

```csharp
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Application.Persistence;
using Domains;
using Microsoft.EntityFrameworkCore;
using Serilog;
using VWare.Calculator.Service.Base;

namespace VWare.Calculator.Service.Infrastructure
{
    /// <summary>
    /// Tracks which SnappShop products were successfully priced.
    /// Used for incremental inventory reset.
    /// </summary>
    public class SuccessTracker : BaseClass
    {
        private static readonly ILogger _logger = Log.ForContext<SuccessTracker>();
        private readonly DbService _dbService;

        public SuccessTracker(DbService dbService)
        {
            _dbService = dbService;
        }

        /// <summary>
        /// Gets all products that were successfully priced in previous runs.
        /// </summary>
        public async Task<HashSet<string>> GetPreviousSuccessProductsAsync(CancellationToken ct = default)
        {
            var dbContext = _dbService.DbContext();
            try
            {
                var products = await dbContext.CalculatorSuccessTracking
                    .AsNoTracking()
                    .Select(t => t.SnappShopProductId)
                    .ToListAsync(ct);

                _logger.Information(\"{Method}: Found {Count} previously successful products in tracking table.\",
                    GetThis(), products.Count);

                return new HashSet<string>(products, StringComparer.OrdinalIgnoreCase);
            }
            finally
            {
                dbContext.Dispose();
            }
        }

        /// <summary>
        /// Checks if this is the first run (no tracking data exists).
        /// </summary>
        public async Task<bool> IsFirstRunAsync(CancellationToken ct = default)
        {
            var dbContext = _dbService.DbContext();
            try
            {
                var hasAny = await dbContext.CalculatorSuccessTracking.AnyAsync(ct);
                return !hasAny;
            }
            finally
            {
                dbContext.Dispose();
            }
        }

        /// <summary>
        /// Updates tracking table with current run's successful products.
        /// Uses upsert logic - insert new, update existing.
        /// </summary>
        public async Task UpdateSuccessTrackingAsync(
            IEnumerable<SuccessRecord> successRecords,
            Guid? calculatorRunId = null,
            CancellationToken ct = default)
        {
            var dbContext = _dbService.DbContext();
            try
            {
                var now = DateTime.UtcNow;
                var recordsList = successRecords.ToList();

                if (recordsList.Count == 0)
                {
                    _logger.Warning(\"{Method}: No success records to update.\", GetThis());
                    return;
                }

                // Get existing tracking records
                var productIds = recordsList.Select(r => r.SnappShopProductId).ToList();
                var existingTracking = await dbContext.CalculatorSuccessTracking
                    .Where(t => productIds.Contains(t.SnappShopProductId))
                    .ToDictionaryAsync(t => t.SnappShopProductId, StringComparer.OrdinalIgnoreCase, ct);

                int updated = 0, inserted = 0;

                foreach (var record in recordsList)
                {
                    if (existingTracking.TryGetValue(record.SnappShopProductId, out var existing))
                    {
                        // Update existing
                        existing.LastSuccessAtUtc = now;
                        existing.LastPrice = record.Price;
                        existing.LastSupplierKey = record.SupplierKey;
                        existing.CalculatorRunId = calculatorRunId;
                        updated++;
                    }
                    else
                    {
                        // Insert new
                        dbContext.CalculatorSuccessTracking.Add(new CalculatorSuccessTracking
                        {
                            SnappShopProductId = record.SnappShopProductId,
                            LastSuccessAtUtc = now,
                            LastPrice = record.Price,
                            LastSupplierKey = record.SupplierKey,
                            CalculatorRunId = calculatorRunId
                        });
                        inserted++;
                    }
                }

                await dbContext.SaveChangesAsync(ct);

                _logger.Information(\"{Method}: Updated {Updated}, inserted {Inserted} tracking records.\",
                    GetThis(), updated, inserted);
            }
            finally
            {
                dbContext.Dispose();
            }
        }

        /// <summary>
        /// Removes products from tracking that are no longer successful.
        /// </summary>
        public async Task<List<string>> RemoveStaleTrackingAsync(
            HashSet<string> currentSuccessProducts,
            CancellationToken ct = default)
        {
            var dbContext = _dbService.DbContext();
            try
            {
                // Find products in tracking that are NOT in current success
                var staleTracking = await dbContext.CalculatorSuccessTracking
                    .Where(t => !currentSuccessProducts.Contains(t.SnappShopProductId))
                    .ToListAsync(ct);

                if (staleTracking.Count == 0)
                {
                    _logger.Information(\"{Method}: No stale tracking records to remove.\", GetThis());
                    return new List<string>();
                }

                var staleProductIds = staleTracking.Select(t => t.SnappShopProductId).ToList();

                dbContext.CalculatorSuccessTracking.RemoveRange(staleTracking);
                await dbContext.SaveChangesAsync(ct);

                _logger.Warning(\"{Method}: Removed {Count} stale tracking records: {Products}\",
                    GetThis(), staleTracking.Count, 
                    string.Join(\", \", staleProductIds.Take(20)) + (staleProductIds.Count > 20 ? \"...\" : \"\"));

                return staleProductIds;
            }
            finally
            {
                dbContext.Dispose();
            }
        }
    }

    /// <summary>
    /// Record of a successful price calculation.
    /// </summary>
    public class SuccessRecord
    {
        public string SnappShopProductId { get; set; } = string.Empty;
        public decimal? Price { get; set; }
        public string? SupplierKey { get; set; }
    }
}
```

### ✅ GATE 2 VERIFICATION

```bash
# Build must succeed
cd Client/VWare.Calculator.Service
dotnet build
```

**STOP HERE if build fails. Fix before continuing.**

---

## 🚧 GATE 3: Crawler Launcher Service

### 3.1 Create CrawlerLauncher

Create file: `Client/VWare.Calculator.Service/Infrastructure/CrawlerLauncher.cs`

```csharp
using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Options;
using Serilog;
using VWare.Calculator.Service.Base;

namespace VWare.Calculator.Service.Infrastructure
{
    /// <summary>
    /// Launches Crawler service when Calculator detects stale prices.
    /// Waits for Crawler to complete by polling for fresh prices.
    /// </summary>
    public class CrawlerLauncher : BaseClass
    {
        private static readonly ILogger _logger = Log.ForContext<CrawlerLauncher>();
        private readonly SupplierOfferReader _offerReader;
        private readonly CrawlerLauncherSettings _settings;

        public CrawlerLauncher(
            SupplierOfferReader offerReader,
            IOptions<CrawlerLauncherSettings> settings)
        {
            _offerReader = offerReader;
            _settings = settings.Value;
        }

        /// <summary>
        /// Checks if prices are fresh (within 30 minutes).
        /// </summary>
        public async Task<bool> ArePricesFreshAsync(CancellationToken ct = default)
        {
            var recentShops = await _offerReader.GetRecentShopsFromNewSchemaAsync(ct);
            return recentShops != null && recentShops.Count > 0;
        }

        /// <summary>
        /// Launches Crawler and waits for fresh prices.
        /// Returns true if Crawler completed successfully and fresh prices are available.
        /// </summary>
        public async Task<CrawlerLaunchResult> LaunchCrawlerAndWaitAsync(CancellationToken ct = default)
        {
            _logger.Warning(\"{Method}: Prices are stale! Launching Crawler service...\", GetThis());
            Console.WriteLine(\"=== PRICES ARE STALE ===\");
            Console.WriteLine(\"Launching Crawler service automatically...\");

            Process? crawlerProcess = null;
            
            try
            {
                // Resolve crawler project path
                var crawlerPath = ResolveCrawlerPath();
                if (crawlerPath == null)
                {
                    _logger.Error(\"{Method}: Could not find Crawler project path!\", GetThis());
                    return CrawlerLaunchResult.Failed(\"Crawler project not found\");
                }

                _logger.Information(\"{Method}: Starting Crawler from: {Path}\", GetThis(), crawlerPath);
                Console.WriteLine($\"Starting Crawler from: {crawlerPath}\");

                // Start Crawler process
                var startInfo = new ProcessStartInfo
                {
                    FileName = \"dotnet\",
                    Arguments = \"run --no-build\",
                    WorkingDirectory = crawlerPath,
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    CreateNoWindow = true
                };

                crawlerProcess = Process.Start(startInfo);
                
                if (crawlerProcess == null)
                {
                    return CrawlerLaunchResult.Failed(\"Failed to start Crawler process\");
                }

                _logger.Information(\"{Method}: Crawler started with PID {PID}. Waiting for completion...\", 
                    GetThis(), crawlerProcess.Id);
                Console.WriteLine($\"Crawler started (PID: {crawlerProcess.Id}). Waiting for fresh prices...\");

                // Poll for fresh prices
                var timeout = TimeSpan.FromMinutes(_settings.TimeoutMinutes);
                var pollInterval = TimeSpan.FromSeconds(_settings.PollIntervalSeconds);
                var deadline = DateTime.UtcNow + timeout;
                var pollCount = 0;

                while (DateTime.UtcNow < deadline)
                {
                    await Task.Delay(pollInterval, ct);
                    pollCount++;

                    // Check if process exited
                    if (crawlerProcess.HasExited)
                    {
                        _logger.Information(\"{Method}: Crawler process exited with code {Code}\", 
                            GetThis(), crawlerProcess.ExitCode);
                        
                        if (crawlerProcess.ExitCode != 0)
                        {
                            return CrawlerLaunchResult.Failed($\"Crawler exited with error code {crawlerProcess.ExitCode}\");
                        }
                    }

                    // Check for fresh prices
                    var isFresh = await ArePricesFreshAsync(ct);
                    
                    if (isFresh)
                    {
                        var elapsed = DateTime.UtcNow - (deadline - timeout);
                        _logger.Information(\"{Method}: Fresh prices detected after {Elapsed:F1} minutes ({Polls} polls).\", 
                            GetThis(), elapsed.TotalMinutes, pollCount);
                        Console.WriteLine($\"Fresh prices available! (waited {elapsed.TotalMinutes:F1} minutes)\");
                        
                        return CrawlerLaunchResult.Success(elapsed);
                    }

                    // Progress log every 5 polls
                    if (pollCount % 5 == 0)
                    {
                        var remaining = deadline - DateTime.UtcNow;
                        _logger.Information(\"{Method}: Still waiting for Crawler... ({Remaining:F1} min remaining)\",
                            GetThis(), remaining.TotalMinutes);
                        Console.WriteLine($\"Waiting for Crawler... ({remaining.TotalMinutes:F1} min remaining)\");
                    }
                }

                // Timeout reached
                _logger.Error(\"{Method}: Timeout waiting for Crawler after {Minutes} minutes!\", 
                    GetThis(), _settings.TimeoutMinutes);
                Console.WriteLine($\"ERROR: Timeout after {_settings.TimeoutMinutes} minutes!\");
                
                return CrawlerLaunchResult.TimedOut(timeout);
            }
            catch (Exception ex)
            {
                _logger.Error(ex, \"{Method}: Exception while running Crawler\", GetThis());
                return CrawlerLaunchResult.Failed($\"Exception: {ex.Message}\");
            }
            finally
            {
                // Ensure process is cleaned up
                if (crawlerProcess != null && !crawlerProcess.HasExited)
                {
                    try
                    {
                        crawlerProcess.Kill();
                        _logger.Warning(\"{Method}: Killed Crawler process due to timeout/error\", GetThis());
                    }
                    catch { /* Ignore cleanup errors */ }
                }
                crawlerProcess?.Dispose();
            }
        }

        private string? ResolveCrawlerPath()
        {
            // Try configured path first
            if (!string.IsNullOrEmpty(_settings.CrawlerProjectPath))
            {
                var configuredPath = Path.GetFullPath(_settings.CrawlerProjectPath);
                if (Directory.Exists(configuredPath))
                {
                    return configuredPath;
                }
            }

            // Try relative paths from current directory
            var candidates = new[]
            {
                \"../VWare.Crawler.Service\",
                \"../../VWare.Crawler.Service\",
                \"../Client/VWare.Crawler.Service\",
                Path.Combine(AppContext.BaseDirectory, \"..\", \"..\", \"..\", \"..\", \"VWare.Crawler.Service\")
            };

            foreach (var candidate in candidates)
            {
                var fullPath = Path.GetFullPath(candidate);
                if (Directory.Exists(fullPath) && File.Exists(Path.Combine(fullPath, \"VWare.Crawler.Service.csproj\")))
                {
                    return fullPath;
                }
            }

            return null;
        }
    }

    public class CrawlerLauncherSettings
    {
        /// <summary>
        /// Maximum time to wait for Crawler to complete (minutes). Default: 35
        /// </summary>
        public int TimeoutMinutes { get; set; } = 35;

        /// <summary>
        /// How often to check for fresh prices (seconds). Default: 30
        /// </summary>
        public int PollIntervalSeconds { get; set; } = 30;

        /// <summary>
        /// Path to Crawler project. Default: auto-detect
        /// </summary>
        public string? CrawlerProjectPath { get; set; }
    }

    public class CrawlerLaunchResult
    {
        public bool IsSuccess { get; private set; }
        public bool IsTimeout { get; private set; }
        public string? ErrorMessage { get; private set; }
        public TimeSpan? Duration { get; private set; }

        public static CrawlerLaunchResult Success(TimeSpan duration) => new()
        {
            IsSuccess = true,
            Duration = duration
        };

        public static CrawlerLaunchResult Failed(string error) => new()
        {
            IsSuccess = false,
            ErrorMessage = error
        };

        public static CrawlerLaunchResult TimedOut(TimeSpan timeout) => new()
        {
            IsSuccess = false,
            IsTimeout = true,
            ErrorMessage = $\"Timeout after {timeout.TotalMinutes:F0} minutes\",
            Duration = timeout
        };
    }
}
```

### ✅ GATE 3 VERIFICATION

```bash
# Build must succeed
cd Client/VWare.Calculator.Service
dotnet build
```

**STOP HERE if build fails. Fix before continuing.**

---

## 🚧 GATE 4: Smart Inventory Resetter

### 4.1 Create SmartInventoryResetter

Create file: `Client/VWare.Calculator.Service/Infrastructure/SmartInventoryResetter.cs`

```csharp
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Application.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Serilog;
using SnappShopAdmin.Models;
using VWare.Calculator.Service.Base;

namespace VWare.Calculator.Service.Infrastructure
{
    /// <summary>
    /// Smart inventory reset that only resets products that lost their prices.
    /// First run: Full reset of all products.
    /// Subsequent runs: Only reset products that were SUCCESS before but aren't now.
    /// </summary>
    public class SmartInventoryResetter : BaseClass
    {
        private static readonly ILogger _logger = Log.ForContext<SmartInventoryResetter>();
        private readonly DbService _dbService;
        private readonly SuccessTracker _successTracker;
        private readonly SettingsModel _settings;

        public SmartInventoryResetter(
            DbService dbService,
            SuccessTracker successTracker,
            IOptionsMonitor<SettingsModel> settingsMonitor)
        {
            _dbService = dbService;
            _successTracker = successTracker;
            _settings = settingsMonitor.CurrentValue;
        }

        /// <summary>
        /// Performs smart inventory reset based on tracking history.
        /// First run = full reset, subsequent runs = incremental.
        /// </summary>
        /// <param name=\"currentSuccessProducts\">Products that have prices in current run</param>
        /// <param name=\"snappShopClient\">Client to call SnappShop API</param>
        /// <param name=\"ct\">Cancellation token</param>
        /// <returns>Result with counts</returns>
        public async Task<SmartResetResult> ResetInventorySmartAsync(
            HashSet<string> currentSuccessProducts,
            Func<List<string>, Task<(bool Success, int Count)>> resetProductsFunc,
            CancellationToken ct = default)
        {
            var isFirstRun = await _successTracker.IsFirstRunAsync(ct);

            if (isFirstRun)
            {
                _logger.Warning(\"{Method}: === FIRST RUN DETECTED === Performing FULL inventory reset...\", GetThis());
                Console.WriteLine(\"=== FIRST RUN: Full inventory reset ===\");
                
                // Return indicator that full reset is needed
                return SmartResetResult.RequiresFullReset();
            }

            // Get products that were successful before
            var previousSuccess = await _successTracker.GetPreviousSuccessProductsAsync(ct);

            // Find products that lost their prices
            var productsToReset = previousSuccess
                .Where(p => !currentSuccessProducts.Contains(p))
                .ToList();

            if (productsToReset.Count == 0)
            {
                _logger.Information(\"{Method}: No products lost their prices. Skipping reset.\", GetThis());
                Console.WriteLine(\"No products need reset (all previous SUCCESS products still have prices)\");
                return SmartResetResult.NothingToReset();
            }

            _logger.Warning(\"{Method}: {Count} products lost their prices and will be reset: {Products}\",
                GetThis(), productsToReset.Count,
                string.Join(\", \", productsToReset.Take(10)) + (productsToReset.Count > 10 ? \"...\" : \"\"));
            Console.WriteLine($\"Resetting {productsToReset.Count} products that lost their prices...\");

            // Reset only these specific products
            var (success, resetCount) = await resetProductsFunc(productsToReset);

            return new SmartResetResult
            {
                IsSuccess = success,
                ResetCount = resetCount,
                ProductsReset = productsToReset,
                WasFullReset = false
            };
        }

        /// <summary>
        /// Updates tracking after successful run.
        /// Adds new successes, removes products that lost prices.
        /// </summary>
        public async Task UpdateTrackingAfterRunAsync(
            IEnumerable<SuccessRecord> successRecords,
            Guid? calculatorRunId = null,
            CancellationToken ct = default)
        {
            var records = successRecords.ToList();
            var currentProductIds = records.Select(r => r.SnappShopProductId).ToHashSet(StringComparer.OrdinalIgnoreCase);

            // Update tracking with current successes
            await _successTracker.UpdateSuccessTrackingAsync(records, calculatorRunId, ct);

            // Remove stale tracking (products no longer successful)
            await _successTracker.RemoveStaleTrackingAsync(currentProductIds, ct);

            _logger.Information(\"{Method}: Tracking updated. {Count} products currently successful.\",
                GetThis(), records.Count);
        }
    }

    public class SmartResetResult
    {
        public bool IsSuccess { get; set; }
        public bool RequiresFullReset { get; set; }
        public bool WasFullReset { get; set; }
        public int ResetCount { get; set; }
        public List<string> ProductsReset { get; set; } = new();

        public static SmartResetResult RequiresFullReset() => new()
        {
            RequiresFullReset = true,
            WasFullReset = true
        };

        public static SmartResetResult NothingToReset() => new()
        {
            IsSuccess = true,
            ResetCount = 0
        };
    }
}
```

### ✅ GATE 4 VERIFICATION

```bash
# Build must succeed
cd Client/VWare.Calculator.Service
dotnet build
```

**STOP HERE if build fails. Fix before continuing.**

---

## 🚧 GATE 5: Update Configuration

### 5.1 Update appsettings.json

Add these sections to `Client/VWare.Calculator.Service/appsettings.json`:

```json
{
  \"CrawlerAutoTrigger\": {
    \"Enabled\": true,
    \"TimeoutMinutes\": 35,
    \"PollIntervalSeconds\": 30,
    \"CrawlerProjectPath\": \"../VWare.Crawler.Service\"
  },
  
  \"SmartInventoryReset\": {
    \"Enabled\": true
  }
}
```

**NOTE:** Add these at the root level of the JSON, alongside existing \"ConnectionStrings\", \"SnappShop\", etc.

### 5.2 Update Program.cs

Add service registrations to `Client/VWare.Calculator.Service/Program.cs`:

Find where services are registered and add:

```csharp
// Add these service registrations
services.Configure<CrawlerLauncherSettings>(context.Configuration.GetSection(\"CrawlerAutoTrigger\"));
services.AddSingleton<CrawlerLauncher>();
services.AddSingleton<SuccessTracker>();
services.AddSingleton<SmartInventoryResetter>();
```

**Also add the using statement at the top:**
```csharp
using VWare.Calculator.Service.Infrastructure;
```

### ✅ GATE 5 VERIFICATION

```bash
# Build must succeed
cd Client/VWare.Calculator.Service
dotnet build

# Check config is valid JSON
cat appsettings.json | python -m json.tool > /dev/null && echo \"JSON is valid\" || echo \"JSON is INVALID\"
```

**STOP HERE if build fails or JSON is invalid. Fix before continuing.**

---

## 🚧 GATE 6: Integrate into Core.cs

This is the most critical gate. You will modify `Core.cs` to use the new components.

### 6.1 Add Dependencies to Core Constructor

Find the `Core` class constructor and add new dependencies:

```csharp
private readonly CrawlerLauncher _crawlerLauncher;
private readonly SuccessTracker _successTracker;
private readonly SmartInventoryResetter _smartResetter;
private readonly IConfiguration _configuration;

public Core(
    IOptionsMonitor<SettingsModel> settingsMonitor,
    GoogleSheet googleSheet,
    Price price,
    CacheService cache,
    Excel excel,
    DbService dbService,
    ISnappShopClient snappShopClient,
    IAppClock clock,
    CrawlerLauncher crawlerLauncher,        // NEW
    SuccessTracker successTracker,           // NEW
    SmartInventoryResetter smartResetter,    // NEW
    IConfiguration configuration)            // NEW
{
    // ... existing assignments ...
    _crawlerLauncher = crawlerLauncher;
    _successTracker = successTracker;
    _smartResetter = smartResetter;
    _configuration = configuration;
}
```

### 6.2 Add Freshness Check at Start of ExecuteCorePipelineAsync

Find `ExecuteCorePipelineAsync` method. After the settings check and before `ReloadSettingsFromGoogleSheetAsync`, add:

```csharp
// === FRESHNESS CHECK - AUTO-TRIGGER CRAWLER IF NEEDED ===
var crawlerAutoTriggerEnabled = _configuration.GetValue<bool>(\"CrawlerAutoTrigger:Enabled\", true);

if (crawlerAutoTriggerEnabled)
{
    var areFresh = await _crawlerLauncher.ArePricesFreshAsync();
    
    if (!areFresh)
    {
        _logger.Warning(\"{Method}: === PRICES ARE STALE === Triggering Crawler automatically...\", GetThis());
        
        var launchResult = await _crawlerLauncher.LaunchCrawlerAndWaitAsync();
        
        if (!launchResult.IsSuccess)
        {
            _logger.Error(\"{Method}: Crawler failed! {Error}\", GetThis(), launchResult.ErrorMessage);
            Console.WriteLine($\"ERROR: Crawler failed - {launchResult.ErrorMessage}\");
            
            if (launchResult.IsTimeout)
            {
                Console.WriteLine(\"Consider increasing CrawlerAutoTrigger:TimeoutMinutes in appsettings.json\");
            }
            
            return; // Abort - cannot calculate with stale prices
        }
        
        _logger.Information(\"{Method}: Crawler completed successfully. Proceeding with calculations.\", GetThis());
    }
    else
    {
        _logger.Information(\"{Method}: Prices are fresh. Proceeding with calculations.\", GetThis());
    }
}
// === END FRESHNESS CHECK ===
```

### 6.3 Replace Inventory Reset Logic

Find the inventory reset section (around line 1238-1274). Replace the ENTIRE block with:

```csharp
// === SMART INVENTORY RESET ===
var smartResetEnabled = _configuration.GetValue<bool>(\"SmartInventoryReset:Enabled\", true);

if (!_settings.IsQaMode && _settings.Calculator.SnappShop.ResetStockBeforeRun)
{
    if (smartResetEnabled)
    {
        _logger.Warning(\"{Method}: === SMART INVENTORY RESET ===\", GetThis());
        
        // We need to know current success products BEFORE reset
        // But we haven't calculated yet, so check if first run
        var isFirstRun = await _successTracker.IsFirstRunAsync();
        
        if (isFirstRun)
        {
            _logger.Warning(\"{Method}: First run detected - performing FULL inventory reset\", GetThis());
            Console.WriteLine(\"=== FIRST RUN: Full inventory reset ===\");
            
            var alsoDisable = _settings.Calculator.SnappShop.ResetAlsoDisable;
            var (resetOk, resetCount, disabledCount) = await ResetSnappShopInventoryAsync(alsoDisable);
            
            if (!resetOk)
            {
                _logger.Error(\"{Method}: Failed to reset inventory! Aborting.\", GetThis());
                Console.WriteLine(\"ERROR: Failed to reset inventory!\");
                return;
            }
            
            _logger.Warning(\"{Method}: Full reset complete: {Count} products\", GetThis(), resetCount);
            Console.WriteLine($\"Full reset complete: {resetCount} products\");
        }
        else
        {
            _logger.Information(\"{Method}: Incremental reset will happen AFTER calculations.\", GetThis());
            Console.WriteLine(\"Incremental reset mode - will reset only products that lose prices after calculations\");
        }
        
        _logger.Warning(\"{Method}: === END SMART INVENTORY RESET SETUP ===\", GetThis());
    }
    else
    {
        // Original full reset logic
        _logger.Warning(\"{Method}: === INVENTORY RESET PHASE (FULL) ===\", GetThis());
        _logger.Warning(\"{Method}: Resetting all product inventory to 0...\", GetThis());
        Console.WriteLine(\"Resetting all product inventory to 0...\");

        var alsoDisable = _settings.Calculator.SnappShop.ResetAlsoDisable;
        var (resetOk, resetCount, disabledCount) = await ResetSnappShopInventoryAsync(alsoDisable);

        if (resetOk)
        {
            _logger.Warning(\"{Method}: Successfully reset inventory for {Count} products (disabled: {DisabledCount})\", 
                GetThis(), resetCount, disabledCount);
            Console.WriteLine($\"Reset inventory for {resetCount} products (disabled: {disabledCount})\");
        }
        else
        {
            _logger.Error(\"{Method}: Failed to reset inventory! Aborting to prevent stale data.\", GetThis());
            Console.WriteLine(\"ERROR: Failed to reset inventory!\");
            return;
        }

        _logger.Warning(\"{Method}: === END INVENTORY RESET ===\", GetThis());
    }
}
else if (_settings.IsQaMode)
{
    _logger.Warning(\"{Method}: QA MODE - Skipping inventory reset\", GetThis());
    Console.WriteLine(\"QA MODE: Skipping inventory reset\");
}
// === END SMART INVENTORY RESET ===
```

### 6.4 Add Post-Calculation Tracking and Incremental Reset

Find where the Calculator processing loop ends (after all products are processed, before the method returns).

You need to collect SUCCESS results and then do the incremental reset. This is typically after the main processing loop.

Add this code after processing is complete:

```csharp
// === POST-CALCULATION: Update tracking and incremental reset ===
var smartResetEnabled = _configuration.GetValue<bool>(\"SmartInventoryReset:Enabled\", true);

if (smartResetEnabled && !_settings.IsQaMode)
{
    // Collect success records from this run
    // You need to track these during the main loop - add a list to collect them
    // For now, we'll query from SnappShopOfferSnapshots
    
    _logger.Information(\"{Method}: Updating success tracking...\", GetThis());
    
    // This needs to be collected during processing - see note below
    // await _smartResetter.UpdateTrackingAfterRunAsync(successRecords);
    
    // Perform incremental reset for products that lost prices
    var isFirstRun = await _successTracker.IsFirstRunAsync();
    if (!isFirstRun)
    {
        var previousSuccess = await _successTracker.GetPreviousSuccessProductsAsync();
        var currentSuccess = /* collect from your success results */;
        
        var productsToReset = previousSuccess
            .Where(p => !currentSuccess.Contains(p))
            .ToList();
        
        if (productsToReset.Count > 0)
        {
            _logger.Warning(\"{Method}: Resetting {Count} products that lost prices: {Products}\",
                GetThis(), productsToReset.Count,
                string.Join(\", \", productsToReset.Take(10)));
            Console.WriteLine($\"Resetting {productsToReset.Count} products that lost prices...\");
            
            await ResetSpecificProductsStockAsync(productsToReset);
        }
    }
}
// === END POST-CALCULATION ===
```

### 6.5 Add Method to Reset Specific Products

Add this new method to `Core.cs`:

```csharp
/// <summary>
/// Resets stock to 0 for specific products only (not all products).
/// Used for incremental reset.
/// </summary>
private async Task<(bool Success, int Count)> ResetSpecificProductsStockAsync(List<string> productIds)
{
    if (productIds == null || productIds.Count == 0)
    {
        return (true, 0);
    }

    var stopwatch = System.Diagnostics.Stopwatch.StartNew();
    _logger.Information(\"{Method}: Resetting stock for {Count} specific products...\", GetThis(), productIds.Count);
    
    var token = await GetSnappShopAutomationTokenAsync();
    var shopCode = _settings.Calculator.SnappShop.ShopCode;

    try
    {
        var productUpdateList = productIds.Select(id => new ProductAutomationChangeUpdate_Product
        {
            Id = id,
            Stock = 0,
            Price = 1001 // Dummy price for validation
        }).ToList();

        SnappShopAdmin.Services.Automation.ProductService productService = new();

        int batchSize = 50;
        int delayBetweenBatchesMs = 3000;
        int successCount = 0;
        List<string> errors = new();

        for (int index = 0; index < productUpdateList.Count; index += batchSize)
        {
            var batch = productUpdateList.Skip(index).Take(batchSize).ToList();
            var updateModel = new ProductAutomationChangeUpdateModel { Products = batch };
            
            var result = await productService.ProductChangeStockAsync(
                token, shopCode, updateModel, _settings.Calculator.SnappShop.UserAgent);

            if (result != null && result.IsSuccess)
            {
                successCount += batch.Count;
            }
            else
            {
                errors.Add($\"Batch {index / batchSize + 1} failed\");
            }

            if (index + batchSize < productUpdateList.Count)
            {
                await Task.Delay(delayBetweenBatchesMs);
            }
        }

        stopwatch.Stop();
        _logger.Information(\"{Method}: Reset {Count}/{Total} products in {Duration}\", 
            GetThis(), successCount, productIds.Count, stopwatch.Elapsed);

        return (errors.Count == 0, successCount);
    }
    catch (Exception ex)
    {
        _logger.Error(ex, \"{Method}: Failed to reset specific products\", GetThis());
        return (false, 0);
    }
}
```

### 6.6 Track SUCCESS During Processing

You need to collect SUCCESS products during the main processing loop.

Find the main processing loop in `Core.cs` where products are iterated. Add a collection to track successes:

```csharp
// At the start of the calculation method, add:
var successRecords = new List<SuccessRecord>();

// Inside the loop, when a product is successfully priced, add:
if (/* success condition */)
{
    successRecords.Add(new SuccessRecord
    {
        SnappShopProductId = /* the SnappShop product ID */,
        Price = /* the calculated price */,
        SupplierKey = /* the winning supplier */
    });
}
```

**NOTE:** The exact location depends on the existing code structure. Look for where SUCCESS is logged and add the tracking there.

### ✅ GATE 6 VERIFICATION

```bash
# Build MUST succeed
cd Client/VWare.Calculator.Service
dotnet build

# If build fails, check:
# 1. All using statements are present
# 2. Constructor parameters match DI registrations
# 3. Method signatures are correct
```

**STOP HERE if build fails. This is the most complex gate - debug carefully.**

---

## 🚧 GATE 7: End-to-End Testing

### 7.1 Test First Run (Full Reset)

First, clear the tracking table to simulate first run:

```sql
-- Clear tracking to test first-run behavior
TRUNCATE TABLE CalculatorSuccessTracking;
```

Run Calculator:

```bash
cd Client/VWare.Calculator.Service
dotnet run
```

**Expected behavior:**
1. Checks freshness → if stale, runs Crawler
2. Detects first run → performs FULL inventory reset
3. Processes products
4. Populates CalculatorSuccessTracking table

**Verify:**
```sql
-- Should have records now
SELECT COUNT(*) as TrackingCount FROM CalculatorSuccessTracking;
-- Expected: ~106 (same as SUCCESS count)

SELECT TOP 10 * FROM CalculatorSuccessTracking ORDER BY LastSuccessAtUtc DESC;
```

### 7.2 Test Subsequent Run (Incremental Reset)

Run Calculator again immediately:

```bash
dotnet run
```

**Expected behavior:**
1. Checks freshness → prices should be fresh (skip Crawler)
2. NOT first run → skip full reset
3. Processes products
4. After processing: resets only products that lost prices (should be 0 or few)

**Check logs for:**
- \"Incremental reset mode\"
- \"No products need reset\" OR \"Resetting X products that lost prices\"

### 7.3 Test Auto-Trigger Crawler

Wait 31+ minutes (or manually update timestamps to be old):

```sql
-- Make prices appear stale (only for testing!)
UPDATE SupplierOffers SET LastCrawledAtUtc = DATEADD(MINUTE, -60, GETUTCDATE());
```

Run Calculator:

```bash
dotnet run
```

**Expected behavior:**
1. Detects stale prices
2. Automatically launches Crawler
3. Waits for Crawler to complete
4. Proceeds with calculations

### ✅ GATE 7 VERIFICATION

All tests must pass:
- [ ] First run: Full reset works
- [ ] Subsequent run: Incremental reset works
- [ ] Auto-trigger: Crawler launches when prices stale
- [ ] SUCCESS count matches tracking table count

---

## 📊 Final Verification Summary

Run these queries to verify everything:

```sql
-- 1. Tracking table has data
SELECT COUNT(*) as TrackingRecords FROM CalculatorSuccessTracking;

-- 2. Tracking matches recent SUCCESS count
SELECT 
    (SELECT COUNT(*) FROM CalculatorSuccessTracking) as Tracked,
    -- Compare with your last run's SUCCESS count from logs
    106 as ExpectedFromLogs;

-- 3. Check recent tracking entries
SELECT TOP 20 
    SnappShopProductId,
    LastPrice,
    LastSupplierKey,
    LastSuccessAtUtc
FROM CalculatorSuccessTracking
ORDER BY LastSuccessAtUtc DESC;
```

---

## 🎯 Success Criteria

- [ ] Build succeeds with no errors
- [ ] CalculatorSuccessTracking table exists and has data
- [ ] First run performs full reset
- [ ] Subsequent runs perform incremental reset only
- [ ] Stale prices trigger Crawler automatically
- [ ] Calculator waits for Crawler and then proceeds
- [ ] SUCCESS count is same or better than before (~106)

---

## 🚨 Rollback

If issues occur, you can disable the new features:

```json
// appsettings.json
{
  \"CrawlerAutoTrigger\": {
    \"Enabled\": false
  },
  \"SmartInventoryReset\": {
    \"Enabled\": false
  }
}
```

This will revert to original behavior (no auto-trigger, full reset every time).

---

## 📁 Files Created/Modified Summary

### New Files:
```
Domains/Domains/CalculatorSuccessTracking.cs
Domains/Persistence/Configurations/CalculatorSuccessTrackingConfiguration.cs
Client/VWare.Calculator.Service/Infrastructure/SuccessTracker.cs
Client/VWare.Calculator.Service/Infrastructure/CrawlerLauncher.cs
Client/VWare.Calculator.Service/Infrastructure/SmartInventoryResetter.cs
Domains/Persistence/Migrations/[timestamp]_AddCalculatorSuccessTracking.cs
```

### Modified Files:
```
Domains/Persistence/ApplicationDbContext.cs (add DbSet)
Client/VWare.Calculator.Service/Program.cs (register services)
Client/VWare.Calculator.Service/appsettings.json (add config)
Client/VWare.Calculator.Service/Infrastructure/Core.cs (main integration)
```
`
}
Response

Successfully wrote to D:/Games/V Ware/codex/VWare/CLAUDE_TASK.md (1325 lines) ✅ File written successfully! (1325 lines)
            
💡 Performance tip: For optimal speed, consider chunking files into ≤30 line pieces in future operations.
