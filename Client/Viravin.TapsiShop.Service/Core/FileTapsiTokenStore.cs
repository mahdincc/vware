using System.Text.Json;
using Microsoft.Extensions.Options;
using Serilog;
using Viravin.TapsiShop.Service.Options;
using ILogger = Serilog.ILogger;

namespace Viravin.TapsiShop.Service.Core
{
    public sealed class FileTapsiTokenStore : ITapsiTokenStore
    {
        private readonly TapsiTokenStoreOptions _options;
        private readonly ILogger _logger = Log.ForContext<FileTapsiTokenStore>();
        private readonly object _lock = new();

        public FileTapsiTokenStore(IOptions<TapsiTokenStoreOptions> options)
        {
            _options = options?.Value ?? new TapsiTokenStoreOptions();
        }

        public bool TryLoad(out TapsiTokenSnapshot snapshot)
        {
            snapshot = new TapsiTokenSnapshot();

            if (!_options.Enabled)
            {
                return false;
            }

            var path = ResolvePath();
            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
            {
                return false;
            }

            try
            {
                var json = File.ReadAllText(path);
                var loaded = JsonSerializer.Deserialize<TapsiTokenSnapshot>(json, new JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true
                });

                if (loaded == null || string.IsNullOrWhiteSpace(loaded.Token))
                {
                    return false;
                }

                snapshot = loaded;
                _logger.Information("Tapsi token store: loaded cached token. ExpiresAt={ExpiresAt}", loaded.ExpiresAt);
                return true;
            }
            catch (Exception ex)
            {
                _logger.Warning(ex, "Tapsi token store: failed to read cached token.");
                return false;
            }
        }

        public void Save(TapsiTokenSnapshot snapshot)
        {
            if (!_options.Enabled)
            {
                return;
            }

            var path = ResolvePath();
            if (string.IsNullOrWhiteSpace(path))
            {
                return;
            }

            try
            {
                var directory = Path.GetDirectoryName(path);
                if (!string.IsNullOrWhiteSpace(directory))
                {
                    Directory.CreateDirectory(directory);
                }

                var json = JsonSerializer.Serialize(snapshot);
                var tempPath = path + ".tmp";

                lock (_lock)
                {
                    File.WriteAllText(tempPath, json);
                    File.Copy(tempPath, path, true);
                    File.Delete(tempPath);
                }

                _logger.Information("Tapsi token store: saved refreshed token. ExpiresAt={ExpiresAt}", snapshot.ExpiresAt);
            }
            catch (Exception ex)
            {
                _logger.Warning(ex, "Tapsi token store: failed to save refreshed token.");
            }
        }

        private string ResolvePath()
        {
            if (string.IsNullOrWhiteSpace(_options.FilePath))
            {
                return string.Empty;
            }

            if (Path.IsPathRooted(_options.FilePath))
            {
                return _options.FilePath;
            }

            return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, _options.FilePath);
        }
    }
}
