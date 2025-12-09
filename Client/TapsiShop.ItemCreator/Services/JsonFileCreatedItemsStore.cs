using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace TapsiShop.ItemCreator.Services
{
    public class JsonFileCreatedItemsStore : ICreatedItemsStore
    {
        private readonly string _filePath;

        public JsonFileCreatedItemsStore()
        {
            var basePath = AppContext.BaseDirectory;
            _filePath = Path.Combine(basePath, "created_items.json");
        }

        public async Task<HashSet<long>> LoadAsync(CancellationToken cancellationToken = default)
        {
            if (!File.Exists(_filePath))
            {
                return new HashSet<long>();
            }

            try
            {
                using var stream = File.OpenRead(_filePath);
                var ids = await JsonSerializer.DeserializeAsync<HashSet<long>>(stream, cancellationToken: cancellationToken);
                return ids ?? new HashSet<long>();
            }
            catch
            {
                return new HashSet<long>();
            }
        }

        public async Task SaveAsync(HashSet<long> createdIds, CancellationToken cancellationToken = default)
        {
            try
            {
                var directory = Path.GetDirectoryName(_filePath);
                if (!string.IsNullOrEmpty(directory))
                {
                    Directory.CreateDirectory(directory);
                }

                using var stream = File.Create(_filePath);
                await JsonSerializer.SerializeAsync(stream, createdIds, cancellationToken: cancellationToken);
            }
            catch
            {
                // Ignore persistence failures; deduplication is best-effort.
            }
        }
    }
}
