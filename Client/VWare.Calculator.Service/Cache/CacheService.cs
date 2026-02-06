using System.Collections.Concurrent;
using System.Runtime.Caching;
using System.Text.Json;

namespace VWare.Calculator.Service.Cache;

/// <summary>
/// Thread-safe cache service with statistics tracking, bulk operations, and cache warming.
/// </summary>
public class CacheService
{
    #region Fields and Variables
    private static readonly Lazy<CacheService> _instance = new Lazy<CacheService>(() => new CacheService());
    private readonly MemoryCache _cache;
    private readonly string _basePath;
    private string _cacheFilePath;
    private readonly ConcurrentDictionary<string, byte> _cacheKeys;
    private readonly object _statsLock = new();

    // Statistics tracking
    private long _hits;
    private long _misses;
    private long _sets;
    private long _removes;
    private DateTime _statsResetTime;

    public static CacheService Instance => _instance.Value;
    #endregion

    #region Statistics Properties
    /// <summary>
    /// Total number of cache hits since last reset.
    /// </summary>
    public long Hits => Interlocked.Read(ref _hits);

    /// <summary>
    /// Total number of cache misses since last reset.
    /// </summary>
    public long Misses => Interlocked.Read(ref _misses);

    /// <summary>
    /// Total number of cache set operations since last reset.
    /// </summary>
    public long Sets => Interlocked.Read(ref _sets);

    /// <summary>
    /// Total number of cache remove operations since last reset.
    /// </summary>
    public long Removes => Interlocked.Read(ref _removes);

    /// <summary>
    /// Cache hit ratio (0.0 to 1.0). Returns 0 if no operations performed.
    /// </summary>
    public double HitRatio
    {
        get
        {
            var totalRequests = Hits + Misses;
            return totalRequests > 0 ? (double)Hits / totalRequests : 0.0;
        }
    }

    /// <summary>
    /// Current number of items in cache.
    /// </summary>
    public int Count => _cacheKeys.Count;

    /// <summary>
    /// Time when statistics were last reset.
    /// </summary>
    public DateTime StatsResetTime => _statsResetTime;
    #endregion

    #region Constructor
    public CacheService()
    {
        _cache = new MemoryCache("ViravinCacheService");
        _basePath = AppDomain.CurrentDomain.BaseDirectory + "cache-files\\";
        _cacheFilePath = _basePath + "cache.json";
        _cacheKeys = new ConcurrentDictionary<string, byte>();
        _statsResetTime = DateTime.UtcNow;
    }
    #endregion

    #region Core Methods
    public T? Get<T>(string key)
    {
        if (_cache.Contains(key))
        {
            Interlocked.Increment(ref _hits);
            return (T)_cache.Get(key);
        }
        Interlocked.Increment(ref _misses);
        return default(T);
    }

    public void Set<T>(string key, T value, DateTimeOffset absoluteExpiration)
    {
        var policy = new CacheItemPolicy { AbsoluteExpiration = absoluteExpiration };
        _cache.Set(key, value, policy);
        _cacheKeys.TryAdd(key, 0);
        Interlocked.Increment(ref _sets);
    }

    public void Remove(string key)
    {
        if (_cache.Contains(key))
        {
            _cache.Remove(key);
            Interlocked.Increment(ref _removes);
        }
        _cacheKeys.TryRemove(key, out _);
    }

    public void ClearAll()
    {
        foreach (var key in _cacheKeys.Keys)
        {
            _cache.Remove(key);
        }
        _cacheKeys.Clear();
    }

    public List<T>? GetAll<T>()
    {
        try
        {
            var cacheItems = new List<T>();
            foreach (var item in _cache)
            {
                cacheItems.Add((T)_cache.Get(item.Key));
            }
            return cacheItems;
        }
        catch
        {
            return null;
        }
    }
    #endregion

    #region Bulk Operations
    /// <summary>
    /// Sets multiple cache entries at once with the same expiration.
    /// </summary>
    /// <typeparam name="T">Type of values to cache.</typeparam>
    /// <param name="entries">Dictionary of key-value pairs to cache.</param>
    /// <param name="absoluteExpiration">Expiration time for all entries.</param>
    /// <returns>Number of entries successfully added.</returns>
    public int SetMany<T>(IDictionary<string, T> entries, DateTimeOffset absoluteExpiration)
    {
        if (entries == null || entries.Count == 0)
            return 0;

        var policy = new CacheItemPolicy { AbsoluteExpiration = absoluteExpiration };
        int count = 0;

        foreach (var entry in entries)
        {
            if (entry.Value != null)
            {
                _cache.Set(entry.Key, entry.Value, policy);
                _cacheKeys.TryAdd(entry.Key, 0);
                count++;
            }
        }

        Interlocked.Add(ref _sets, count);
        return count;
    }

    /// <summary>
    /// Gets multiple cache entries at once.
    /// </summary>
    /// <typeparam name="T">Type of values to retrieve.</typeparam>
    /// <param name="keys">Collection of keys to retrieve.</param>
    /// <returns>Dictionary of found key-value pairs. Missing keys are not included.</returns>
    public IDictionary<string, T> GetMany<T>(IEnumerable<string> keys)
    {
        var result = new Dictionary<string, T>();
        if (keys == null)
            return result;

        foreach (var key in keys)
        {
            if (_cache.Contains(key))
            {
                result[key] = (T)_cache.Get(key);
                Interlocked.Increment(ref _hits);
            }
            else
            {
                Interlocked.Increment(ref _misses);
            }
        }

        return result;
    }

    /// <summary>
    /// Removes multiple cache entries at once.
    /// </summary>
    /// <param name="keys">Collection of keys to remove.</param>
    /// <returns>Number of entries removed.</returns>
    public int RemoveMany(IEnumerable<string> keys)
    {
        if (keys == null)
            return 0;

        int count = 0;
        foreach (var key in keys)
        {
            if (_cache.Contains(key))
            {
                _cache.Remove(key);
                count++;
            }
            _cacheKeys.TryRemove(key, out _);
        }

        Interlocked.Add(ref _removes, count);
        return count;
    }
    #endregion

    #region Statistics Methods
    /// <summary>
    /// Resets all cache statistics to zero.
    /// </summary>
    public void ResetStatistics()
    {
        Interlocked.Exchange(ref _hits, 0);
        Interlocked.Exchange(ref _misses, 0);
        Interlocked.Exchange(ref _sets, 0);
        Interlocked.Exchange(ref _removes, 0);
        _statsResetTime = DateTime.UtcNow;
    }

    /// <summary>
    /// Gets a snapshot of current cache statistics.
    /// </summary>
    public CacheStatistics GetStatistics()
    {
        return new CacheStatistics
        {
            Hits = Hits,
            Misses = Misses,
            Sets = Sets,
            Removes = Removes,
            HitRatio = HitRatio,
            ItemCount = Count,
            ResetTime = StatsResetTime,
            SnapshotTime = DateTime.UtcNow
        };
    }
    #endregion

    #region Cache Warming
    /// <summary>
    /// Warms the cache by loading data from the default cache file.
    /// </summary>
    /// <typeparam name="T">Type of cached values.</typeparam>
    /// <returns>Number of entries loaded, or -1 if warming failed.</returns>
    public int WarmCache<T>()
    {
        return WarmCacheFromFile<T>(_cacheFilePath);
    }

    /// <summary>
    /// Warms the cache by loading data from a specific file.
    /// </summary>
    /// <typeparam name="T">Type of cached values.</typeparam>
    /// <param name="filePath">Path to the cache file.</param>
    /// <param name="expirationHours">Hours until cached entries expire. Default is 2.</param>
    /// <returns>Number of entries loaded, or -1 if warming failed.</returns>
    public int WarmCacheFromFile<T>(string filePath, int expirationHours = 2)
    {
        try
        {
            if (!File.Exists(filePath))
                return 0;

            var json = File.ReadAllText(filePath, System.Text.Encoding.UTF8);
            var jsonSerializerOptions = new JsonSerializerOptions
            {
                Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
                WriteIndented = true
            };
            var cacheEntries = JsonSerializer.Deserialize<Dictionary<string, T>>(json, jsonSerializerOptions);

            if (cacheEntries == null || cacheEntries.Count == 0)
                return 0;

            var expiration = DateTimeOffset.UtcNow.AddHours(expirationHours);
            return SetMany(cacheEntries, expiration);
        }
        catch
        {
            return -1;
        }
    }
    #endregion

    #region File Persistence
    public bool SaveCacheToFile(string fileName = "")
    {
        bool result = false;

        try
        {
            var cacheEntries = new Dictionary<string, object>();
            foreach (var key in _cacheKeys.Keys)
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
            File.WriteAllText(_cacheFilePath, json, System.Text.Encoding.UTF8);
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
                var json = File.ReadAllText(_cacheFilePath, System.Text.Encoding.UTF8);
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
                        _cacheKeys.TryAdd(entry.Key, 0);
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

/// <summary>
/// Snapshot of cache statistics at a point in time.
/// </summary>
public class CacheStatistics
{
    /// <summary>Total cache hits since reset.</summary>
    public long Hits { get; set; }

    /// <summary>Total cache misses since reset.</summary>
    public long Misses { get; set; }

    /// <summary>Total set operations since reset.</summary>
    public long Sets { get; set; }

    /// <summary>Total remove operations since reset.</summary>
    public long Removes { get; set; }

    /// <summary>Hit ratio (0.0 to 1.0).</summary>
    public double HitRatio { get; set; }

    /// <summary>Current number of items in cache.</summary>
    public int ItemCount { get; set; }

    /// <summary>When statistics were last reset.</summary>
    public DateTime ResetTime { get; set; }

    /// <summary>When this snapshot was taken.</summary>
    public DateTime SnapshotTime { get; set; }

    /// <summary>Duration since last reset.</summary>
    public TimeSpan Duration => SnapshotTime - ResetTime;

    public override string ToString()
    {
        return $"Cache Stats: {Hits} hits, {Misses} misses ({HitRatio:P1} hit rate), {ItemCount} items, {Sets} sets, {Removes} removes over {Duration.TotalMinutes:F1} min";
    }
}
