using System.Runtime.Caching;
using System.Text.Json;

namespace Viravin.Calculator.Cache
{
    public class CacheService
    {
        #region Fields and Variables
        private static readonly Lazy<CacheService> _instance = new Lazy<CacheService>(() => new CacheService());
        private readonly MemoryCache _cache;
        private readonly string _basePath;
        private string _cacheFilePath;
        private readonly List<string> _cacheKeys;

        public static CacheService Instance
        {
            get
            {
                return _instance.Value;
            }
        }
        #endregion

        #region Constructor
        public CacheService()
        {
            _cache = new MemoryCache("ViravinCacheService");
            _basePath = AppDomain.CurrentDomain.BaseDirectory + "cache-files\\";
            _cacheFilePath = _basePath + "cache.json";
            _cacheKeys = new List<string>();
        }
        #endregion

        #region Methods
        public T? Get<T>(string key)
        {
            if (_cache.Contains(key))
            {
                return (T)_cache.Get(key);
            }
            return default(T);
        }

        public void Set<T>(string key, T value, DateTimeOffset absoluteExpiration)
        {
            var policy = new CacheItemPolicy { AbsoluteExpiration = absoluteExpiration };
            _cache.Set(key, value, policy);
            if (!_cacheKeys.Contains(key))
            {
                _cacheKeys.Add(key);
            }
        }

        public void Remove(string key)
        {
            if (_cache.Contains(key))
            {
                _cache.Remove(key);
            }
            if (_cacheKeys.Contains(key))
            {
                _cacheKeys.Remove(key);
            }
        }

        public void ClearAll()
        {
            foreach (var key in _cacheKeys)
            {
                _cache.Remove(key);
            }
            _cacheKeys.Clear();
        }

        public List<object>? GetAll()
        {
            var cacheItems = new List<object>();
            foreach (var item in _cache)
            {
                cacheItems.Add((object)_cache.Get(item.Key));
            }

            return cacheItems;
        }

        public bool SaveCacheToFile(string fileName = "")
        {
            bool result = false;

            try
            {
                var cacheEntries = new Dictionary<string, object>();
                foreach (var key in _cacheKeys)
                {
                    if (_cache.Contains(key))
                    {
                        cacheEntries[key] = _cache.Get(key);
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
                if (fileName != "")
                {
                    _cacheFilePath = _basePath + fileName;
                }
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

        public bool LoadCacheFromFile<T>(string filePath = "")
        {
            bool result = false;
            try
            {
                if (filePath != "")
                {
                    _cacheFilePath = filePath;
                }
                if (File.Exists(_cacheFilePath))
                {
                    var json = File.ReadAllText(_cacheFilePath, System.Text.ASCIIEncoding.UTF8);
                    var jsonSerializerOptions = new JsonSerializerOptions
                    {
                        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
                        WriteIndented = true
                    };
                    var cacheEntries = JsonSerializer.Deserialize<Dictionary<string, T>>(json, jsonSerializerOptions);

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
        #endregion
    }
}