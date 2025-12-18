using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Domains.Enums;
using VWare.Crawler.Service.Domain;

namespace VWare.Crawler.Service.Utilities
{
    public static class FixtureCatalog
    {
        private static readonly string[] FixtureExtensions = { ".html", ".txt" };

        public static IReadOnlyList<CrawlTarget> LoadTargets(string fixturesPath, Shop shop, int max)
        {
            if (string.IsNullOrWhiteSpace(fixturesPath))
            {
                return Array.Empty<CrawlTarget>();
            }

            var resolvedPath = Path.GetFullPath(fixturesPath);
            if (File.Exists(resolvedPath))
            {
                return new[] { CreateTarget(shop, resolvedPath, 1) };
            }

            if (!Directory.Exists(resolvedPath))
            {
                return Array.Empty<CrawlTarget>();
            }

            var shopDirectory = ResolveShopDirectory(resolvedPath, shop) ?? resolvedPath;
            if (!Directory.Exists(shopDirectory))
            {
                return Array.Empty<CrawlTarget>();
            }

            var files = Directory
                .EnumerateFiles(shopDirectory, "*.*", SearchOption.TopDirectoryOnly)
                .Where(f => FixtureExtensions.Contains(Path.GetExtension(f), StringComparer.OrdinalIgnoreCase))
                .OrderBy(f => f, StringComparer.OrdinalIgnoreCase)
                .Take(Math.Max(max, 1))
                .ToList();

            var targets = new List<CrawlTarget>(files.Count);
            var index = 1;
            foreach (var file in files)
            {
                targets.Add(CreateTarget(shop, file, index++));
            }

            return targets;
        }

        private static string? ResolveShopDirectory(string fixturesRoot, Shop shop)
        {
            var shopName = shop.ToString();
            var known = new Dictionary<Shop, string>(new Dictionary<Shop, string>
            {
                { Shop.Kalamik, "Kalamik Pages" },
                { Shop.SnappShop, "Snappshop" },
                { Shop.GooshiOnline, "Gooshi-Online" }
            });

            if (known.TryGetValue(shop, out var folder))
            {
                var candidate = Path.Combine(fixturesRoot, folder);
                if (Directory.Exists(candidate))
                {
                    return candidate;
                }
            }

            var matching = Directory
                .EnumerateDirectories(fixturesRoot, "*", SearchOption.TopDirectoryOnly)
                .FirstOrDefault(dir => dir.Contains(shopName, StringComparison.OrdinalIgnoreCase));

            return matching;
        }

        private static CrawlTarget CreateTarget(Shop shop, string filePath, int index)
        {
            var metadata = LoadMetadata(filePath);
            var raw = File.ReadAllText(filePath);
            var url = metadata?.Url ?? FixtureContentReader.TryExtractUrl(raw) ?? $"fixture://{Path.GetFileName(filePath)}";
            var kind = MapKind(metadata?.Kind);

            return new CrawlTarget
            {
                Shop = shop,
                Url = url,
                UrlKind = kind,
                FixturePath = filePath,
                FixtureMetadata = metadata
            };
        }

        private static CrawlUrlKind MapKind(string? kind)
        {
            if (string.IsNullOrWhiteSpace(kind))
            {
                return CrawlUrlKind.Product;
            }

            if (Enum.TryParse(kind, true, out CrawlUrlKind parsed))
            {
                return parsed;
            }

            return CrawlUrlKind.Product;
        }

        private static FixtureMetadata? LoadMetadata(string filePath)
        {
            var fixtureJson = Path.ChangeExtension(filePath, ".fixture.json");
            var metaJson = Path.ChangeExtension(filePath, ".meta.json");
            var candidate = File.Exists(fixtureJson) ? fixtureJson : File.Exists(metaJson) ? metaJson : null;

            if (candidate == null)
            {
                return null;
            }

            try
            {
                var json = File.ReadAllText(candidate);
                return JsonSerializer.Deserialize<FixtureMetadata>(json, new JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true
                });
            }
            catch
            {
                return null;
            }
        }
    }
}
