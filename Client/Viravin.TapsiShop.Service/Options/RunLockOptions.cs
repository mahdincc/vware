namespace Viravin.TapsiShop.Service.Options;

/// <summary>
/// Options for run-level concurrency lock.
/// </summary>
public class RunLockOptions
{
    /// <summary>
    /// Gets or sets whether the run lock is enabled.
    /// Default: true.
    /// </summary>
    public bool Enabled { get; set; } = true;

    /// <summary>
    /// Gets or sets the path to the lock file.
    /// Default: Cache/Locks/Viravin.TapsiShop.Service.lock
    /// </summary>
    public string LockFilePath { get; set; } = Path.Combine("Cache", "Locks", "Viravin.TapsiShop.Service.lock");

    /// <summary>
    /// Gets or sets whether to fail fast when lock cannot be acquired.
    /// If true, throws exception. If false, logs warning and continues.
    /// Default: true.
    /// </summary>
    public bool FailFastOnConflict { get; set; } = true;
}
