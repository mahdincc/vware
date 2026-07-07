using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using Serilog;

namespace Crawler.Providers.Lipak
{
    public sealed class LipakProductParserOptions
    {
        public bool EnableDebugLogging { get; init; }
        public bool EnablePayloadDump { get; init; }
        public string? DumpDirectory { get; init; }
    }

    public sealed class LipakProductParser
    {
        private const string TomanToken = "\u062a\u0648\u0645\u0627\u0646";

        public LipakProductParseResult Parse(string url, string html, LipakProductParserOptions? options = null)
        {
            var result = new LipakProductParseResult();
            options ??= new LipakProductParserOptions();

            var normalizedHtml = LipakNuxtPayloadExtractor.NormalizeHtml(html);
            if (!LipakNuxtPayloadExtractor.TryExtract(normalizedHtml, out var extract))
            {
                result.Warnings.Add("Lipak payload not found.");
                return result;
            }

            if (!LipakNuxtPayloadDecoder.TryDecode(extract.Json, out var payload, out var error))
            {
                result.Warnings.Add($"Lipak payload decode failed: {error}");
                return result;
            }

            var graph = LipakNuxtPayloadDecoder.FindVariantGraph(payload);
            if (graph == null)
            {
                result.Warnings.Add("Lipak variant graph not found.");
                return result;
            }

            if (options.EnablePayloadDump)
            {
                TryWriteDump(options, url, normalizedHtml, extract.Json, extract.Source);
            }

            var productState = graph.ProductState;
            var product = BuildProductRecord(url, productState);
            if (string.IsNullOrWhiteSpace(product.ProductUrl))
            {
                product.ProductUrl = NormalizeUrl(url);
            }

            var currencyHint = ResolveCurrencyHint(normalizedHtml);
            var expectsToman = currencyHint == "IRT" ||
                               normalizedHtml.IndexOf(TomanToken, StringComparison.OrdinalIgnoreCase) >= 0;

            var availableIds = BuildAvailableIds(graph.AvailableVariants);
            var extractedAt = DateTime.UtcNow;

            foreach (var token in graph.Variants.OfType<JObject>())
            {
                var variantId = GetString(token["id"]);
                var saleId = GetString(token["saleId"]);
                var colorName = GetString(token["colorName"]);
                var colorHex = GetString(token["colorHex"]);
                var warrantyName = GetString(token["guarantee"]);

                var inStock = ResolveInStock(token, availableIds);
                var currentVariant = ResolveCurrentVariant(graph.CurrentVariant, variantId, saleId);
                var selection = LipakPriceSelector.SelectPrice(token, currentVariant, options.EnableDebugLogging);

                var finalPrice = selection.Price;
                var currency = currencyHint;
                if (finalPrice.HasValue)
                {
                    finalPrice = NormalizePrice(finalPrice.Value, expectsToman, ref currency);
                }

                if (selection.Price == null && options.EnableDebugLogging)
                {
                    Log.Debug(
                        "Lipak missing price. VariantId={VariantId} SaleId={SaleId} Url={Url}",
                        variantId,
                        saleId,
                        product.ProductUrl);
                }

                var variantKey = BuildVariantKey(variantId, saleId, product.LpId, colorHex, null);

                product.Variants.Add(new LipakVariantRecord
                {
                    VariantId = variantId,
                    SaleId = saleId,
                    VariantKey = variantKey,
                    ColorId = NormalizeToken(colorHex),
                    ColorName = NormalizeToken(colorName),
                    WarrantyId = null,
                    WarrantyName = NormalizeToken(warrantyName),
                    InStock = inStock ?? false,
                    FinalPrice = finalPrice,
                    Currency = currency,
                    RawFieldUsed = selection.FieldUsed,
                    ExtractedAtUtc = extractedAt
                });
            }

            result.Product = product;
            return result;
        }

        private static LipakProductRecord BuildProductRecord(string url, JObject productState)
        {
            var lpId = GetString(productState["lpId"]);
            var title = GetString(productState["title"]);
            var englishTitle = GetString(productState["englishTitle"]);
            var slug = GetString(productState["slug"]);
            var pgSlug = GetString(productState["pgSlug"]) ?? GetString(productState["productGroup"]?["slug"]);
            var brand = ExtractNamed(productState["brand"], "name", "title");
            var category = ExtractNamed(productState["productGroup"], "name", "title");

            var productUrl = BuildProductUrl(url, pgSlug, slug);

            return new LipakProductRecord
            {
                LpId = NormalizeToken(lpId),
                Title = NormalizeToken(title),
                EnglishTitle = NormalizeToken(englishTitle),
                Brand = NormalizeToken(brand),
                Category = NormalizeToken(category),
                Slug = NormalizeToken(slug),
                PgSlug = NormalizeToken(pgSlug),
                ProductUrl = productUrl
            };
        }

        private static string BuildProductUrl(string url, string? pgSlug, string? slug)
        {
            var baseUrl = "https://lipak.com/";
            if (string.IsNullOrWhiteSpace(pgSlug) || string.IsNullOrWhiteSpace(slug))
            {
                return NormalizeUrl(url);
            }

            var cleanedSlug = slug.StartsWith("lp-", StringComparison.OrdinalIgnoreCase)
                ? slug.Substring(3)
                : slug;
            return $"{baseUrl}categories/{pgSlug.Trim('/')}/lp-{cleanedSlug.Trim('/')}/";
        }

        private static string NormalizeUrl(string url)
        {
            if (string.IsNullOrWhiteSpace(url))
            {
                return string.Empty;
            }

            if (Uri.TryCreate(url, UriKind.Absolute, out var uri))
            {
                return uri.ToString();
            }

            return $"https://lipak.com/{url.TrimStart('/')}";
        }

        private static string? GetString(JToken? token)
        {
            return token?.Type == JTokenType.String ? token.Value<string>() : token?.ToString();
        }

        private static string? ExtractNamed(JToken? token, params string[] keys)
        {
            if (token is not JObject obj)
            {
                return GetString(token);
            }

            foreach (var key in keys)
            {
                var value = GetString(obj[key]);
                if (!string.IsNullOrWhiteSpace(value))
                {
                    return value;
                }
            }

            return null;
        }

        private static HashSet<string> BuildAvailableIds(JArray? availableVariants)
        {
            var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (availableVariants == null)
            {
                return ids;
            }

            foreach (var variant in availableVariants.OfType<JObject>())
            {
                var id = GetString(variant["id"]);
                var saleId = GetString(variant["saleId"]);
                if (!string.IsNullOrWhiteSpace(id))
                {
                    ids.Add(id);
                }
                if (!string.IsNullOrWhiteSpace(saleId))
                {
                    ids.Add(saleId);
                }
            }

            return ids;
        }

        private static bool? ResolveInStock(JObject variant, HashSet<string> availableIds)
        {
            if (variant.TryGetValue("stock", out var stockToken))
            {
                var stock = stockToken?.ToString();
                if (!string.IsNullOrWhiteSpace(stock))
                {
                    if (stock.Contains("inStock", StringComparison.OrdinalIgnoreCase))
                    {
                        return true;
                    }

                    if (stock.Contains("noStock", StringComparison.OrdinalIgnoreCase) ||
                        stock.Contains("out", StringComparison.OrdinalIgnoreCase))
                    {
                        return false;
                    }
                }
            }

            if (variant["available"]?.Type == JTokenType.Boolean)
            {
                return variant.Value<bool>("available");
            }

            var saleType = GetString(variant["saleType"]);
            if (!string.IsNullOrWhiteSpace(saleType))
            {
                if (string.Equals(saleType, "STOP", StringComparison.OrdinalIgnoreCase))
                {
                    return false;
                }

                if (string.Equals(saleType, "NORMAL", StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            var variantId = GetString(variant["id"]);
            var saleId = GetString(variant["saleId"]);
            if (!string.IsNullOrWhiteSpace(variantId) && availableIds.Contains(variantId))
            {
                return true;
            }

            if (!string.IsNullOrWhiteSpace(saleId) && availableIds.Contains(saleId))
            {
                return true;
            }

            return null;
        }

        private static JObject? ResolveCurrentVariant(JObject? current, string? variantId, string? saleId)
        {
            if (current == null)
            {
                return null;
            }

            var currentId = GetString(current["id"]);
            var currentSaleId = GetString(current["saleId"]);
            if (!string.IsNullOrWhiteSpace(variantId) && string.Equals(variantId, currentId, StringComparison.OrdinalIgnoreCase))
            {
                return current;
            }

            if (!string.IsNullOrWhiteSpace(saleId) && string.Equals(saleId, currentSaleId, StringComparison.OrdinalIgnoreCase))
            {
                return current;
            }

            return null;
        }

        private static long NormalizePrice(long value, bool expectsToman, ref string? currency)
        {
            if (!expectsToman)
            {
                return value;
            }

            currency = "IRT";
            if (value % 10 == 0)
            {
                return value / 10;
            }

            return value;
        }

        private static string? ResolveCurrencyHint(string html)
        {
            if (string.IsNullOrWhiteSpace(html))
            {
                return null;
            }

            if (html.IndexOf("\"priceCurrency\":\"IRR\"", StringComparison.OrdinalIgnoreCase) >= 0 ||
                html.IndexOf("\"currency\":\"IRR\"", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return "IRR";
            }

            if (html.IndexOf("\"priceCurrency\":\"IRT\"", StringComparison.OrdinalIgnoreCase) >= 0 ||
                html.IndexOf("\"currency\":\"IRT\"", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return "IRT";
            }

            return null;
        }

        private static string BuildVariantKey(string? variantId, string? saleId, string? lpId, string? colorId, string? warrantyId)
        {
            if (!string.IsNullOrWhiteSpace(variantId))
            {
                return variantId;
            }

            if (!string.IsNullOrWhiteSpace(saleId))
            {
                return saleId;
            }

            var parts = new List<string>();
            if (!string.IsNullOrWhiteSpace(lpId))
            {
                parts.Add(lpId);
            }
            if (!string.IsNullOrWhiteSpace(colorId))
            {
                parts.Add(colorId);
            }
            if (!string.IsNullOrWhiteSpace(warrantyId))
            {
                parts.Add(warrantyId);
            }

            return parts.Count == 0 ? "lipak" : string.Join(':', parts);
        }

        private static string? NormalizeToken(string? value)
        {
            return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
        }

        private static void TryWriteDump(LipakProductParserOptions options, string url, string html, string json, string source)
        {
            try
            {
                var directory = options.DumpDirectory;
                if (string.IsNullOrWhiteSpace(directory))
                {
                    directory = Path.Combine(Path.GetTempPath(), "lipak-dumps");
                }

                Directory.CreateDirectory(directory);

                var stamp = DateTime.UtcNow.ToString("yyyyMMdd_HHmmssfff", CultureInfo.InvariantCulture);
                var safeTag = SanitizeFileName(url);
                var htmlPath = Path.Combine(directory, $"lipak_{stamp}_{source}_{safeTag}.html");
                var jsonPath = Path.Combine(directory, $"lipak_{stamp}_{source}_{safeTag}.json");

                File.WriteAllText(htmlPath, html);
                File.WriteAllText(jsonPath, json);
            }
            catch (Exception ex)
            {
                Log.Warning(ex, "Lipak debug dump failed.");
            }
        }

        private static string SanitizeFileName(string value)
        {
            var name = value ?? string.Empty;
            foreach (var ch in Path.GetInvalidFileNameChars())
            {
                name = name.Replace(ch, '_');
            }

            return name.Length > 64 ? name.Substring(0, 64) : name;
        }
    }
}
