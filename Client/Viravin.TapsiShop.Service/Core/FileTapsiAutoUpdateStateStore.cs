using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Serilog;
using ILogger = Serilog.ILogger;

namespace Viravin.TapsiShop.Service.Core
{
    public class FileTapsiAutoUpdateStateStore : ITapsiAutoUpdateStateStore
    {
        private const int CurrentVersion = 1;
        private readonly string _statePath;
        private readonly ILogger _logger = Log.ForContext<FileTapsiAutoUpdateStateStore>();
        private static readonly JsonSerializerOptions JsonOptions = new JsonSerializerOptions
        {
            WriteIndented = true,
            PropertyNameCaseInsensitive = true
        };

        public FileTapsiAutoUpdateStateStore()
        {
            _statePath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "tapsi_state.json");
        }

        public async Task<TapsiAutoUpdateState> LoadAsync(CancellationToken cancellationToken = default)
        {
            try
            {
                if (!File.Exists(_statePath))
                {
                    _logger.Information("State store: file not found at {Path}. Starting with empty state.", _statePath);
                    return new TapsiAutoUpdateState();
                }

                await using var stream = File.OpenRead(_statePath);
                var state = await JsonSerializer.DeserializeAsync<TapsiAutoUpdateState>(stream, JsonOptions, cancellationToken);
                if (state == null)
                {
                    _logger.Warning("State store: deserialized null from {Path}. Starting with empty state.", _statePath);
                    return new TapsiAutoUpdateState();
                }

                state.Version = state.Version == 0 ? CurrentVersion : state.Version;
                state.Skus ??= new Dictionary<string, TapsiSkuState>(StringComparer.OrdinalIgnoreCase);

                if (state.Skus.Comparer != StringComparer.OrdinalIgnoreCase)
                {
                    state.Skus = new Dictionary<string, TapsiSkuState>(state.Skus, StringComparer.OrdinalIgnoreCase);
                }

                _logger.Information("State store: loaded state from {Path}. InitialResetDone={InitialResetDone}, ManagedCount={ManagedCount}", _statePath, state.InitialResetDone, state.Skus.Count);
                return state;
            }
            catch (Exception ex)
            {
                _logger.Warning(ex, "State store: failed to load {Path}. Starting with empty state.", _statePath);
                return new TapsiAutoUpdateState();
            }
        }

        public async Task SaveAsync(TapsiAutoUpdateState state, CancellationToken cancellationToken = default)
        {
            if (state == null)
            {
                throw new ArgumentNullException(nameof(state));
            }

            state.Version = CurrentVersion;
            state.Skus ??= new Dictionary<string, TapsiSkuState>(StringComparer.OrdinalIgnoreCase);

            var directory = Path.GetDirectoryName(_statePath);
            if (!string.IsNullOrWhiteSpace(directory) && !Directory.Exists(directory))
            {
                Directory.CreateDirectory(directory);
            }

            var tempPath = _statePath + ".tmp";

            try
            {
                await using (var tempStream = File.Create(tempPath))
                {
                    await JsonSerializer.SerializeAsync(tempStream, state, JsonOptions, cancellationToken);
                    await tempStream.FlushAsync(cancellationToken);
                }

                File.Copy(tempPath, _statePath, true);
                File.Delete(tempPath);

                _logger.Information("State store: saved state to {Path}. ManagedCount={ManagedCount}", _statePath, state.Skus.Count);
            }
            catch (Exception ex)
            {
                _logger.Error(ex, "State store: failed to save state to {Path}", _statePath);
                try
                {
                    if (File.Exists(tempPath))
                    {
                        File.Delete(tempPath);
                    }
                }
                catch
                {
                    // ignore cleanup failures
                }

                throw;
            }
        }
    }
}
