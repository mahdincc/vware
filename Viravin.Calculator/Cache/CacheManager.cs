//using System.Runtime.Caching;
using System.Text.Json;
using Microsoft.Extensions.Caching.Memory;

namespace Viravin.Calculator.Cache
{
    public class CacheManager
    {
        private readonly IMemoryCache _cache;
        private readonly string _basePath;
        private readonly string _cacheFilePath;
        private readonly List<string> _cacheKeys;

        public CacheManager(IMemoryCache cache)
        {
            _basePath = AppDomain.CurrentDomain.BaseDirectory + "cache-files\\";
            _cacheFilePath = _basePath + "cache.json";
            _cache = cache;
            _cacheKeys = new List<string>();
        }

        // Save cache to file
        public bool SaveCacheToFile()
        {
            bool result = false;

            try
            {
                var cacheEntries = new Dictionary<string, object>();
                foreach (var key in _cacheKeys)
                {
                    if (_cache.TryGetValue(key, out var value))
                    {
                        cacheEntries[key] = value;
                    }
                }
                if (!Directory.Exists(_basePath))
                {
                    Directory.CreateDirectory(_basePath);
                }
                var jsonSerializerOptions = new JsonSerializerOptions
                {
                    Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
                    WriteIndented = true
                };
                var json = JsonSerializer.Serialize(cacheEntries, jsonSerializerOptions);
                File.WriteAllText(_cacheFilePath, json, System.Text.ASCIIEncoding.UTF8);
                result = true;
            }
            catch
            {
                result = false;
            }
            return result;
        }

        // Load cache from file
        public bool LoadCacheFromFile()
        {
            bool result = false;
            try
            {
                if (File.Exists(_cacheFilePath))
                {
                    var json = File.ReadAllText(_cacheFilePath, System.Text.ASCIIEncoding.UTF8);
                    var jsonSerializerOptions = new JsonSerializerOptions
                    {
                        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
                        WriteIndented = true
                    };
                    var cacheEntries = JsonSerializer.Deserialize<Dictionary<string, object>>(json, jsonSerializerOptions);

                    if (cacheEntries != null && cacheEntries.Count > 0)
                    {
                        foreach (var entry in cacheEntries)
                        {
                            _cache.Set(entry.Key, entry.Value, DateTimeOffset.UtcNow.AddHours(2));
                            _cacheKeys.Add(entry.Key);
                        }
                        result = true;
                    }
                }
            }
            catch
            {
                result = false;
            }
            return result;
        }

        // Set cache entry
        public void Set<T>(string key, T value, DateTimeOffset absoluteExpiration)
        {
            _cache.Set(key, value, absoluteExpiration);
            if (!_cacheKeys.Contains(key))
            {
                _cacheKeys.Add(key);
            }
        }

        // Get cache entry
        public T Get<T>(string key)
        {
            _cache.TryGetValue(key, out T value);
            return value;
        }

        // Remove cache entry
        public void Remove(string key)
        {
            _cache.Remove(key);
            _cacheKeys.Remove(key);
        }

        // Clear all cache entries
        public void ClearAll()
        {
            foreach (var key in _cacheKeys)
            {
                _cache.Remove(key);
            }
            _cacheKeys.Clear();
        }
    }
}
