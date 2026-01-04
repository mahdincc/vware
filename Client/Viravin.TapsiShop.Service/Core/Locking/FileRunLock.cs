using Microsoft.Extensions.Options;
using Serilog;
using Viravin.TapsiShop.Service.Options;

namespace Viravin.TapsiShop.Service.Core.Locking;

/// <summary>
/// Filesystem-based run lock using exclusive file access.
/// Prevents multiple instances of the service from running concurrently.
/// </summary>
public sealed class FileRunLock : IRunLock
{
    private static readonly Serilog.ILogger _logger = Log.ForContext<FileRunLock>();

    private readonly string _lockFilePath;
    private readonly bool _enabled;
    private FileStream? _lockFileStream;
    private bool _disposed;

    public bool IsHeld => _lockFileStream != null;
    public string LockFilePath => _lockFilePath;

    public FileRunLock(IOptions<RunLockOptions>? options = null)
    {
        var opts = options?.Value ?? new RunLockOptions();
        _enabled = opts.Enabled;

        // Resolve to absolute path relative to base directory
        _lockFilePath = Path.IsPathRooted(opts.LockFilePath)
            ? opts.LockFilePath
            : Path.Combine(AppDomain.CurrentDomain.BaseDirectory, opts.LockFilePath);
    }

    public Task<bool> TryAcquireAsync(CancellationToken ct = default)
    {
        if (!_enabled)
        {
            _logger.Debug("RunLock: Disabled, skipping acquisition");
            return Task.FromResult(true);
        }

        if (_lockFileStream != null)
        {
            _logger.Warning("RunLock: Already held, ignoring duplicate acquire request");
            return Task.FromResult(true);
        }

        try
        {
            // Ensure directory exists
            var directory = Path.GetDirectoryName(_lockFilePath);
            if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
            {
                Directory.CreateDirectory(directory);
                _logger.Debug("RunLock: Created lock directory {Directory}", directory);
            }

            // Try to acquire exclusive lock
            _lockFileStream = new FileStream(
                _lockFilePath,
                FileMode.OpenOrCreate,
                FileAccess.ReadWrite,
                FileShare.None,
                bufferSize: 1,
                FileOptions.DeleteOnClose);

            // Write lock info for diagnostics
            WriteLockInfo();

            _logger.Information("RunLock: Acquired exclusive lock on {Path}", _lockFilePath);
            return Task.FromResult(true);
        }
        catch (IOException ex) when (IsFileLockedException(ex))
        {
            _logger.Warning("RunLock: Failed to acquire lock - another instance is running. Path={Path}", _lockFilePath);
            return Task.FromResult(false);
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "RunLock: Unexpected error acquiring lock on {Path}", _lockFilePath);
            return Task.FromResult(false);
        }
    }

    public void Release()
    {
        if (_lockFileStream == null)
        {
            return;
        }

        try
        {
            _lockFileStream.Dispose();
            _lockFileStream = null;
            _logger.Information("RunLock: Released lock on {Path}", _lockFilePath);
        }
        catch (Exception ex)
        {
            _logger.Warning(ex, "RunLock: Error releasing lock on {Path}", _lockFilePath);
            _lockFileStream = null;
        }
    }

    private void WriteLockInfo()
    {
        if (_lockFileStream == null) return;

        try
        {
            _lockFileStream.SetLength(0);
            using var writer = new StreamWriter(_lockFileStream, leaveOpen: true);
            writer.WriteLine($"PID: {Environment.ProcessId}");
            writer.WriteLine($"Machine: {Environment.MachineName}");
            writer.WriteLine($"AcquiredAt: {DateTime.UtcNow:O}");
            writer.Flush();
        }
        catch
        {
            // Ignore write errors - lock is still valid
        }
    }

    private static bool IsFileLockedException(IOException ex)
    {
        // Windows: ERROR_SHARING_VIOLATION (32), ERROR_LOCK_VIOLATION (33)
        // Linux: Would be different error codes
        var hResult = ex.HResult & 0xFFFF;
        return hResult == 32 || hResult == 33;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        Release();
    }
}
