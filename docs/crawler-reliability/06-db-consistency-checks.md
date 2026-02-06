# Phase 6: Database Consistency Checks

## Why This Matters
The `CrawlerRepository` performs bulk inserts and upserts with buffering. Edge cases can leave data in inconsistent states: orphaned `CrawlerRun` records stuck in "Running" status, duplicate pages within a run, `CrawlerNormalizedItem` records without matching pages, or runs with 0 persisted items despite successful crawls.

## Current Persistence Layer

### CrawlerRepository (from `Sinks/CrawlerRepository.cs`)
```csharp
public sealed class CrawlerRepository : ICrawlRepository
{
    // Lifecycle:
    Task<CrawlerRun> StartRunAsync(CrawlRequest request, ...)     // Creates run with Status=Running
    void BufferPage(CrawlerRun run, ...)                           // Buffers CrawlerPage
    void BufferItem(CrawlerRun run, ...)                           // Buffers CrawlerNormalizedItem
    Task FlushBuffersAsync(...)                                     // Bulk inserts buffered pages/items
    Task FlushIfNeededAsync(..., threshold = 100)                   // Flushes when buffer >= threshold
    Task CompleteRunAsync(CrawlerRun run, CrawlRunSummary summary)  // Updates run to Completed
}
```

### Database Entities
- `CrawlerRun`: Id, Source, Shop, Status, StartedAtUtc, CompletedAtUtc, TotalPages, SuccessCount, FailureCount
- `CrawlerPage`: CrawlerRunId, SourceShop, SourceUrl, RawHash, ErrorType, CapturedAtUtc
- `CrawlerNormalizedItem`: CrawlerRunId, SourceShop, SourceUrl, VariantKey, Price, NormalizedHash

### Risk Scenarios
1. **Orphaned runs**: Process crashes between `StartRunAsync` and `CompleteRunAsync` → run stays "Running" forever
2. **Duplicate pages**: Bulk insert race condition or retry inserts the same page twice
3. **Missing items**: Buffer flush fails partially → some items persisted, others lost
4. **Count mismatch**: `CrawlerRun.TotalPages` doesn't match actual `CrawlerPage` count for that run

---

## Step 1: Post-Run Consistency Validator

A class that runs after `CrawlerRepository.CompleteRunAsync` to verify data integrity.

```
File: Client/VWare.Crawler.Service/Core/Guards/DbConsistencyValidator.cs
Namespace: VWare.Crawler.Service.Core.Guards
```

```csharp
public sealed class DbConsistencyValidator
{
    private readonly ApplicationDbContext _dbContext;
    private readonly ILogger<DbConsistencyValidator> _logger;

    public DbConsistencyValidator(
        ApplicationDbContext dbContext,
        ILogger<DbConsistencyValidator> logger)
    {
        _dbContext = dbContext;
        _logger = logger;
    }

    /// <summary>
    /// Validates consistency for a specific completed run.
    /// Call this after CompleteRunAsync.
    /// </summary>
    public async Task<DbConsistencyReport> ValidateRunAsync(
        Guid runId,
        CrawlRunSummary expectedSummary,
        CancellationToken cancellationToken)
    {
        var issues = new List<string>();

        // 1. Check run exists and is completed
        var run = await _dbContext.CrawlerRuns
            .FirstOrDefaultAsync(r => r.Id == runId, cancellationToken);

        if (run == null)
        {
            issues.Add($"CrawlerRun {runId} not found in database");
            return new DbConsistencyReport(runId, issues);
        }

        if (run.Status != CrawlerRunStatus.Completed)
        {
            issues.Add($"CrawlerRun {runId} status is '{run.Status}', expected 'Completed'");
        }

        // 2. Check page count matches
        var actualPageCount = await _dbContext.CrawlerPages
            .CountAsync(p => p.CrawlerRunId == runId, cancellationToken);

        if (run.TotalPages != actualPageCount)
        {
            issues.Add($"Run.TotalPages={run.TotalPages} but actual CrawlerPage count={actualPageCount}");
        }

        // 3. Check for duplicate RawHash within the run
        var duplicateHashes = await _dbContext.CrawlerPages
            .Where(p => p.CrawlerRunId == runId && p.RawHash != null)
            .GroupBy(p => p.RawHash)
            .Where(g => g.Count() > 1)
            .Select(g => new { Hash = g.Key, Count = g.Count() })
            .ToListAsync(cancellationToken);

        if (duplicateHashes.Count > 0)
        {
            foreach (var dup in duplicateHashes)
            {
                issues.Add($"Duplicate RawHash '{dup.Hash?[..8]}...' appears {dup.Count} times in run");
            }
        }

        // 4. Check normalized items have corresponding pages
        var orphanedItems = await _dbContext.CrawlerNormalizedItems
            .Where(i => i.CrawlerRunId == runId)
            .Where(i => !_dbContext.CrawlerPages
                .Any(p => p.CrawlerRunId == runId
                    && p.SourceShop == i.SourceShop
                    && p.SourceUrl == i.SourceUrl))
            .CountAsync(cancellationToken);

        if (orphanedItems > 0)
        {
            issues.Add($"{orphanedItems} CrawlerNormalizedItem(s) have no matching CrawlerPage");
        }

        // 5. Check success count matches
        var actualSuccessCount = await _dbContext.CrawlerPages
            .CountAsync(p => p.CrawlerRunId == runId && p.ErrorType == CrawlErrorType.None,
                cancellationToken);

        if (Math.Abs(run.SuccessCount - actualSuccessCount) > 1) // allow ±1 for race conditions
        {
            issues.Add($"Run.SuccessCount={run.SuccessCount} but actual success pages={actualSuccessCount}");
        }

        // Log results
        var report = new DbConsistencyReport(runId, issues);

        if (report.IsConsistent)
        {
            _logger.LogInformation("DB consistency check passed for run {RunId}", runId);
        }
        else
        {
            _logger.LogWarning("DB consistency issues for run {RunId}: {Issues}",
                runId, string.Join("; ", issues));
        }

        return report;
    }

    /// <summary>
    /// Finds and reports orphaned runs (stuck in Running status).
    /// Call this on service startup or periodically.
    /// </summary>
    public async Task<IReadOnlyList<OrphanedRunInfo>> FindOrphanedRunsAsync(
        TimeSpan maxRunAge,
        CancellationToken cancellationToken)
    {
        var cutoff = DateTimeOffset.UtcNow - maxRunAge;

        var orphaned = await _dbContext.CrawlerRuns
            .Where(r => r.Status == CrawlerRunStatus.Running && r.StartedAtUtc < cutoff)
            .Select(r => new OrphanedRunInfo
            {
                RunId = r.Id,
                Shop = r.Shop,
                StartedAtUtc = r.StartedAtUtc,
                Age = DateTimeOffset.UtcNow - r.StartedAtUtc
            })
            .ToListAsync(cancellationToken);

        if (orphaned.Count > 0)
        {
            _logger.LogWarning("Found {Count} orphaned CrawlerRun(s) stuck in Running state",
                orphaned.Count);
        }

        return orphaned;
    }

    /// <summary>
    /// Marks orphaned runs as Failed so they don't clutter queries.
    /// </summary>
    public async Task CleanupOrphanedRunsAsync(
        TimeSpan maxRunAge,
        CancellationToken cancellationToken)
    {
        var cutoff = DateTimeOffset.UtcNow - maxRunAge;

        var affected = await _dbContext.CrawlerRuns
            .Where(r => r.Status == CrawlerRunStatus.Running && r.StartedAtUtc < cutoff)
            .ExecuteUpdateAsync(s => s
                .SetProperty(r => r.Status, CrawlerRunStatus.Failed)
                .SetProperty(r => r.CompletedAtUtc, DateTimeOffset.UtcNow),
                cancellationToken);

        if (affected > 0)
        {
            _logger.LogWarning("Cleaned up {Count} orphaned runs → Failed", affected);
        }
    }
}

public sealed class DbConsistencyReport
{
    public Guid RunId { get; }
    public IReadOnlyList<string> Issues { get; }
    public bool IsConsistent => Issues.Count == 0;

    public DbConsistencyReport(Guid runId, IReadOnlyList<string> issues)
    {
        RunId = runId;
        Issues = issues;
    }
}

public sealed class OrphanedRunInfo
{
    public Guid RunId { get; init; }
    public Shop Shop { get; init; }
    public DateTimeOffset StartedAtUtc { get; init; }
    public TimeSpan Age { get; init; }
}
```

---

## Step 2: Wire Into CrawlResultSink

### Modification Target
`Client/VWare.Crawler.Service/Sinks/CrawlResultSink.cs` — `EndRunAsync` method

### Change
After `CompleteRunAsync` succeeds, run the consistency validator:

```csharp
// At the end of EndRunAsync, after all persistence:
if (plan.Request.UseDb)
{
    foreach (var (shop, run) in _runs)
    {
        var summary = summaries.GetValueOrDefault(shop);
        if (summary != null)
        {
            var report = await _consistencyValidator.ValidateRunAsync(
                run.Id, summary, cancellationToken);

            // Log but don't block — this is observability, not a gate
        }
    }
}
```

---

## Step 3: Startup Orphan Cleanup

On service startup, check for orphaned runs and clean them up.

### Modification Target
`Client/VWare.Crawler.Service/CrawlerWorker.cs` — `ExecuteAsync`

### Change
Before running the pipeline:

```csharp
protected override async Task ExecuteAsync(CancellationToken stoppingToken)
{
    using var scope = _services.CreateAsyncScope();

    // NEW: Clean up orphaned runs from previous crashes
    var validator = scope.ServiceProvider.GetRequiredService<DbConsistencyValidator>();
    await validator.CleanupOrphanedRunsAsync(TimeSpan.FromHours(2), stoppingToken);

    // Existing pipeline execution...
    var pipeline = scope.ServiceProvider.GetRequiredService<CrawlPipeline>();
    await pipeline.RunAsync(_request, stoppingToken);
}
```

---

## Step 4: Integration Tests

```
File: Client/VWare.Crawler.Service.Tests/Persistence/CrawlerRepositoryConsistencyTests.cs
Namespace: VWare.Crawler.Service.Tests.Persistence
```

```csharp
public sealed class CrawlerRepositoryConsistencyTests : IAsyncLifetime
{
    // Uses an in-memory EF Core database for testing

    [Fact]
    public async Task ValidateRun_ConsistentData_ReportsNoIssues()
    {
        // Arrange: Create run, insert matching pages and items
        var run = await _repo.StartRunAsync(CreateRequest(Shop.SnappShop), CancellationToken.None);
        _repo.BufferPage(run, CreateFetchResult(), CreateParseResult());
        await _repo.FlushBuffersAsync(CancellationToken.None);
        await _repo.CompleteRunAsync(run, new CrawlRunSummary { TotalPages = 1, SuccessCount = 1 }, CancellationToken.None);

        // Act
        var report = await _validator.ValidateRunAsync(run.Id, summary, CancellationToken.None);

        // Assert
        report.IsConsistent.Should().BeTrue();
    }

    [Fact]
    public async Task ValidateRun_MismatchedPageCount_ReportsIssue()
    {
        // Arrange: Create run with TotalPages=5 but only insert 2 pages
        var run = await _repo.StartRunAsync(CreateRequest(Shop.SnappShop), CancellationToken.None);
        _repo.BufferPage(run, CreateFetchResult(), CreateParseResult());
        _repo.BufferPage(run, CreateFetchResult(), CreateParseResult());
        await _repo.FlushBuffersAsync(CancellationToken.None);
        await _repo.CompleteRunAsync(run, new CrawlRunSummary { TotalPages = 5 }, CancellationToken.None);

        // Act
        var report = await _validator.ValidateRunAsync(run.Id, summary, CancellationToken.None);

        // Assert
        report.IsConsistent.Should().BeFalse();
        report.Issues.Should().Contain(i => i.Contains("TotalPages"));
    }

    [Fact]
    public async Task FindOrphanedRuns_StuckRunning_DetectsOrphan()
    {
        // Arrange: Create a run and never complete it
        var run = await _repo.StartRunAsync(CreateRequest(Shop.SnappShop), CancellationToken.None);
        // Simulate it being old by updating StartedAtUtc
        run.StartedAtUtc = DateTimeOffset.UtcNow.AddHours(-3);
        await _dbContext.SaveChangesAsync();

        // Act
        var orphans = await _validator.FindOrphanedRunsAsync(TimeSpan.FromHours(2), CancellationToken.None);

        // Assert
        orphans.Should().ContainSingle(o => o.RunId == run.Id);
    }

    [Fact]
    public async Task CleanupOrphans_MarksAsFailed()
    {
        // Arrange: Create old stuck run
        var run = await _repo.StartRunAsync(CreateRequest(Shop.SnappShop), CancellationToken.None);
        run.StartedAtUtc = DateTimeOffset.UtcNow.AddHours(-3);
        await _dbContext.SaveChangesAsync();

        // Act
        await _validator.CleanupOrphanedRunsAsync(TimeSpan.FromHours(2), CancellationToken.None);

        // Assert
        var updated = await _dbContext.CrawlerRuns.FindAsync(run.Id);
        updated.Status.Should().Be(CrawlerRunStatus.Failed);
    }

    // In-memory DB setup
    public async Task InitializeAsync()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        _dbContext = new ApplicationDbContext(options);
        _repo = new CrawlerRepository(_dbContext);
        _validator = new DbConsistencyValidator(_dbContext, NullLogger<DbConsistencyValidator>.Instance);
    }

    public async Task DisposeAsync() => await _dbContext.DisposeAsync();
}
```

---

## Step 5: Register in DI

In `Program.cs`:

```csharp
services.AddScoped<DbConsistencyValidator>();
```

Note: scoped, not singleton, because it depends on `ApplicationDbContext` which is scoped.

---

## Verification Checklist

- [ ] `DbConsistencyValidator` created with `ValidateRunAsync`, `FindOrphanedRunsAsync`, `CleanupOrphanedRunsAsync`
- [ ] `DbConsistencyReport` model created
- [ ] `CrawlResultSink.EndRunAsync` calls validator after persistence
- [ ] `CrawlerWorker.ExecuteAsync` cleans up orphaned runs on startup
- [ ] Integration tests with in-memory database cover: consistent data, mismatched counts, orphan detection, orphan cleanup
- [ ] Registered in DI as scoped service
- [ ] Issues logged at Warning level (not blocking)

## Files to Create
| File | Type |
|------|------|
| `Core/Guards/DbConsistencyValidator.cs` | New |
| `Tests/Persistence/CrawlerRepositoryConsistencyTests.cs` | New |

## Files to Modify
| File | Change |
|------|--------|
| `Sinks/CrawlResultSink.cs` | Call `DbConsistencyValidator.ValidateRunAsync` in `EndRunAsync` |
| `CrawlerWorker.cs` | Call `CleanupOrphanedRunsAsync` on startup |
| `Program.cs` | Register `DbConsistencyValidator` in DI |
