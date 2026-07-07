namespace Viravin.TapsiShop.Service.Core.Locking;

/// <summary>
/// Provides run-level concurrency control to prevent multiple instances
/// of the TapsiShop service from running simultaneously.
/// </summary>
public interface IRunLock : IDisposable
{
    /// <summary>
    /// Gets whether the lock is currently held by this instance.
    /// </summary>
    bool IsHeld { get; }

    /// <summary>
    /// Gets the path to the lock file (for diagnostics).
    /// </summary>
    string LockFilePath { get; }

    /// <summary>
    /// Attempts to acquire the run lock.
    /// </summary>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>True if lock was acquired, false if another instance holds it.</returns>
    Task<bool> TryAcquireAsync(CancellationToken ct = default);

    /// <summary>
    /// Releases the run lock if held.
    /// </summary>
    void Release();
}
