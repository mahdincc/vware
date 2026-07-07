using Microsoft.Extensions.Options;
using Viravin.TapsiShop.Service.Core.Locking;
using Viravin.TapsiShop.Service.Options;
using Xunit;

namespace Viravin.TapsiShop.Service.Tests;

/// <summary>
/// Unit tests for FileRunLock implementation.
/// </summary>
public class RunLockTests : IDisposable
{
    private readonly string _testLockDir;
    private readonly List<FileRunLock> _locksToDispose = new();

    public RunLockTests()
    {
        _testLockDir = Path.Combine(Path.GetTempPath(), $"RunLockTests-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_testLockDir);
    }

    public void Dispose()
    {
        foreach (var lockObj in _locksToDispose)
        {
            try { lockObj.Dispose(); } catch { }
        }

        try
        {
            if (Directory.Exists(_testLockDir))
            {
                Directory.Delete(_testLockDir, true);
            }
        }
        catch { }
    }

    private IOptions<RunLockOptions> CreateOptions(string fileName, bool enabled)
    {
        return new TestOptions<RunLockOptions>(new RunLockOptions
        {
            Enabled = enabled,
            LockFilePath = Path.Combine(_testLockDir, fileName),
            FailFastOnConflict = true
        });
    }

    private FileRunLock CreateLock(string fileName = "test.lock", bool enabled = true)
    {
        var options = CreateOptions(fileName, enabled);
        var lockObj = new FileRunLock(options);
        _locksToDispose.Add(lockObj);
        return lockObj;
    }

    /// <summary>
    /// Simple IOptions implementation for testing.
    /// </summary>
    private class TestOptions<T> : IOptions<T> where T : class
    {
        public TestOptions(T value) => Value = value;
        public T Value { get; }
    }

    [Fact]
    public async Task TryAcquireAsync_FirstInstance_ReturnsTrue()
    {
        // Arrange
        var runLock = CreateLock();

        // Act
        var result = await runLock.TryAcquireAsync();

        // Assert
        Assert.True(result);
        Assert.True(runLock.IsHeld);
    }

    [Fact]
    public async Task TryAcquireAsync_SecondInstance_ReturnsFalse()
    {
        // Arrange
        var runLock1 = CreateLock("conflict.lock");
        var runLock2 = CreateLock("conflict.lock");

        // Act
        var result1 = await runLock1.TryAcquireAsync();
        var result2 = await runLock2.TryAcquireAsync();

        // Assert
        Assert.True(result1);
        Assert.False(result2);
        Assert.True(runLock1.IsHeld);
        Assert.False(runLock2.IsHeld);
    }

    [Fact]
    public async Task Release_AfterAcquire_AllowsNewAcquisition()
    {
        // Arrange
        var runLock1 = CreateLock("release.lock");
        var runLock2 = CreateLock("release.lock");

        // Act - first instance acquires and releases
        await runLock1.TryAcquireAsync();
        runLock1.Release();

        // Act - second instance should now succeed
        var result = await runLock2.TryAcquireAsync();

        // Assert
        Assert.False(runLock1.IsHeld);
        Assert.True(result);
        Assert.True(runLock2.IsHeld);
    }

    [Fact]
    public async Task TryAcquireAsync_WhenDisabled_ReturnsTrue()
    {
        // Arrange
        var runLock = CreateLock(enabled: false);

        // Act
        var result = await runLock.TryAcquireAsync();

        // Assert
        Assert.True(result);
        Assert.False(runLock.IsHeld); // Not actually held when disabled
    }

    [Fact]
    public async Task TryAcquireAsync_TwiceOnSameInstance_ReturnsTrue()
    {
        // Arrange
        var runLock = CreateLock("double.lock");

        // Act
        var result1 = await runLock.TryAcquireAsync();
        var result2 = await runLock.TryAcquireAsync(); // Should be idempotent

        // Assert
        Assert.True(result1);
        Assert.True(result2);
        Assert.True(runLock.IsHeld);
    }

    [Fact]
    public void Release_WithoutAcquire_NoOp()
    {
        // Arrange
        var runLock = CreateLock();

        // Act & Assert - should not throw
        runLock.Release();
        Assert.False(runLock.IsHeld);
    }

    [Fact]
    public async Task Dispose_ReleasesLock()
    {
        // Arrange
        var lockPath = Path.Combine(_testLockDir, "dispose.lock");
        var options = new TestOptions<RunLockOptions>(new RunLockOptions
        {
            Enabled = true,
            LockFilePath = lockPath,
            FailFastOnConflict = true
        });

        // Act - create, acquire, and dispose
        var runLock1 = new FileRunLock(options);
        await runLock1.TryAcquireAsync();
        runLock1.Dispose();

        // Assert - new instance should be able to acquire
        var runLock2 = CreateLock("dispose.lock");
        var result = await runLock2.TryAcquireAsync();
        Assert.True(result);
    }

    [Fact]
    public async Task LockFilePath_ReturnsConfiguredPath()
    {
        // Arrange
        var expectedPath = Path.Combine(_testLockDir, "path-test.lock");
        var options = new TestOptions<RunLockOptions>(new RunLockOptions
        {
            Enabled = true,
            LockFilePath = expectedPath,
            FailFastOnConflict = true
        });
        var runLock = new FileRunLock(options);
        _locksToDispose.Add(runLock);

        // Act
        await runLock.TryAcquireAsync();

        // Assert
        Assert.Equal(expectedPath, runLock.LockFilePath);
    }

    [Fact]
    public async Task LockFile_CreatesDirectoryIfNeeded()
    {
        // Arrange
        var nestedDir = Path.Combine(_testLockDir, "nested", "path");
        var lockPath = Path.Combine(nestedDir, "nested.lock");
        var options = new TestOptions<RunLockOptions>(new RunLockOptions
        {
            Enabled = true,
            LockFilePath = lockPath,
            FailFastOnConflict = true
        });
        var runLock = new FileRunLock(options);
        _locksToDispose.Add(runLock);

        // Act
        var result = await runLock.TryAcquireAsync();

        // Assert
        Assert.True(result);
        Assert.True(Directory.Exists(nestedDir));
    }
}
