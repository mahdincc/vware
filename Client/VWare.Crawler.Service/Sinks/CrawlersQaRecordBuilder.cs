using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Domains.Enums;
using Domains.ViewModels;
using GiliX.Common;
using VWare.Calculator.Service.Infrastructure;
using VWare.Crawler.Service.Diagnostics;
using VWare.Crawler.Service.Domain;

namespace VWare.Crawler.Service.Sinks
{
    public static class CrawlersQaRecordBuilder
    {
        private const string ParseVersion = "v1";
        private const int UrlHashLength = 8;
        private const string VariantExactColor = "ExactColorOnly";
        private const string VariantExactColorAndWarranty = "ExactColor+Warranty";
        private const string VariantPartNumber = "PartNumberMatch";
        private const string VariantFallback = "LowestPriceFallback";
        private const string VariantNoPriced = "NoVariantPriced";
        private const string VariantNoColorMatch = "NoColorMatch";
        private const string VariantNoWarrantyMatch = "NoWarrantyMatch";


        private static readonly Regex WarrantyMonthsRegex = new(@"\d+", RegexOptions.Compiled);

        public static CrawlersQaRecord Build(CrawlPlan plan, CrawlAttempt attempt, CrawlParseResult parseResult)
        {
            var request = plan.Request;
            var source = ResolveSource(request, attempt);
            var recordedAtUtc = DateTimeOffset.UtcNow;
            var url = attempt.NormalizedLink ?? attempt.Target.Url ?? string.Empty;
            var urlHash = ResolveUrlHash(attempt, url);
            var host = ResolveHost(url);
            var selection = SelectQaVariant(attempt, parseResult);
            var product = selection.Product;

            var error = MapError(parseResult);
            var outcome = ResolveOutcome(attempt, parseResult);

            var warrantyMonths = attempt.RobotSheetContext?.Warranty.WarrantyMonths;
            var colorRequested = attempt.RobotSheetContext?.RequestedColor?.Trim() ?? string.Empty;

            return new CrawlersQaRecord
            {
                RecordedAtUtc = recordedAtUtc,
                CorrelationId = request.CorrelationId ?? string.Empty,
                RunId = request.RunId ?? string.Empty,
                Environment = ResolveEnvironment(request),
                Source = source,
                Shop = attempt.Target.Shop.ToString(),
                Method = attempt.ShopProfile.Method.ToString(),
                Url = url,
                UrlHash = urlHash,
                Host = host,
                SKU = ResolveSku(attempt, product),
                VariantKey = ResolveVariantKey(attempt, product),
                ColorRequested = colorRequested,
                WarrantyMonthsRequested = warrantyMonths,
                QaVariantMatchStatus = selection.Status,
                AttemptNo = attempt.AttemptIndex > 0 ? attempt.AttemptIndex : null,
                MaxAttempts = attempt.ShopProfile.Options.RepeatCount > 0 ? attempt.ShopProfile.Options.RepeatCount : null,
                DurationMs = attempt.DurationMs,
                QueuedMs = attempt.QueuedMs,
                DelaySeconds = attempt.ShopProfile.Options.Delay > 0 ? (double)attempt.ShopProfile.Options.Delay : null,
                HttpStatus = parseResult.FetchResult.HttpStatusCode,
                ErrorCode = error.ErrorCode,
                ErrorType = error.ErrorType,
                ErrorMessageShort = error.ErrorMessageShort,
                BlockedHint = error.BlockedHint,
                Outcome = outcome,
                PriceRaw = ResolvePriceRaw(product),
                PriceCurrency = product?.PriceUnit ?? string.Empty,
                PriceType = ResolvePriceType(product),
                Stock = ResolveStock(product),
                Title = product?.Name ?? string.Empty,
                ParseVersion = ParseVersion,
                DbWrite = "Skipped",
                DbKey = string.Empty,
                QaWrite = string.Empty,
                Notes = attempt.SkipReason ?? string.Empty,
                SnappshopId = attempt.RobotSheetContext?.Row.SnappShopId?.Trim() ?? string.Empty,
                Hsin = attempt.RobotSheetContext?.Row.TapsiShopHsin?.Trim() ?? string.Empty,
                LastCrawledAtUtc = EnsureUtc(parseResult.FetchResult.CapturedAtUtc)
            };
        }

        private static QaVariantSelection SelectQaVariant(CrawlAttempt attempt, CrawlParseResult parseResult)
        {
            var products = parseResult.Products ?? Array.Empty<ProductShopViewModel>();
            if (products.Count == 0)
            {
                return new QaVariantSelection(null, VariantNoPriced);
            }

            var requestedColor = NormalizeColor(attempt.RobotSheetContext?.RequestedColor);
            var requestedPartNumber = NormalizeToken(attempt.RobotSheetContext?.SupplierPartNumber);
            var warrantyMonthsRequested = attempt.RobotSheetContext?.Warranty.WarrantyMonths;
            var priced = products
                .Where(p => GetFinalPriceValue(p).HasValue)
                .ToList();

            if (priced.Count == 0)
            {
                return new QaVariantSelection(null, VariantNoPriced);
            }

            var inStock = priced.Where(IsInStock).ToList();
            var candidates = inStock.Count > 0 ? inStock : priced;

            var selected = SelectBestCandidate(candidates, requestedColor, warrantyMonthsRequested, requestedPartNumber);
            if (selected == null)
            {
                return new QaVariantSelection(null, VariantNoPriced);
            }

            // ✅ تغییر کلیدی: اگر درخواست رنگ/گارانتی داریم و match واقعی نیست، اصلاً قیمت نده
            var hasColorRequest = !string.IsNullOrWhiteSpace(requestedColor);
            var hasWarrantyRequest = warrantyMonthsRequested.HasValue;

            if (hasColorRequest && selected.ColorScore < 2)
            {
                return new QaVariantSelection(null, VariantNoColorMatch);
            }

            if (hasWarrantyRequest && selected.WarrantyScore < 2)
            {
                return new QaVariantSelection(null, VariantNoWarrantyMatch);
            }

            var status = ResolveMatchStatus(selected, requestedColor, warrantyMonthsRequested, requestedPartNumber);
            if (inStock.Count == 0)
            {
                status = VariantNoPriced;
            }

            return new QaVariantSelection(selected.Product, status);

        }

        private static VariantScore? SelectBestCandidate(
            IReadOnlyList<ProductShopViewModel> matches,
            string requestedColor,
            int? warrantyMonthsRequested,
            string? requestedPartNumber)
        {
            if (matches.Count == 0)
            {
                return null;
            }

            var scored = matches
                .Select((product, index) =>
                {
                    var finalPrice = GetFinalPriceValue(product);
                    var colorScore = GetColorScore(product.Color, requestedColor);
                    var warrantyScore = GetWarrantyScore(product, warrantyMonthsRequested, out var warrantyDelta);
                    var partScore = GetPartNumberScore(product.PartNumber, requestedPartNumber);
                    var totalScore = (colorScore * 100) + (warrantyScore * 10) + partScore;

                    return new VariantScore(
                        product,
                        index,
                        totalScore,
                        colorScore,
                        warrantyScore,
                        partScore,
                        warrantyDelta,
                        finalPrice);
                })
                .OrderByDescending(x => x.TotalScore)
                .ThenBy(x => x.WarrantyDelta ?? int.MaxValue)
                .ThenBy(x => x.Price ?? long.MaxValue)
                .ThenBy(x => x.Index)
                .FirstOrDefault();

            return scored;
        }

        private static long? GetFinalPriceValue(ProductShopViewModel product)
        {
            if (product.PriceWithDiscount > 0)
            {
                return product.PriceWithDiscount;
            }

            return product.Price > 0 ? product.Price : null;
        }

        private static string NormalizeColor(string? color)
        {
            return string.IsNullOrWhiteSpace(color) ? string.Empty : StripInvisibleChars(color.Trim());
        }

        /// <summary>
        /// Strips invisible Unicode formatting characters commonly found in Persian/RTL text.
        /// </summary>
        private static string StripInvisibleChars(string input)
        {
            if (string.IsNullOrEmpty(input))
            {
                return input;
            }

            // Remove: RLM, LRM, ZWNJ, ZWJ, Zero-Width Space, BOM
            return input
                .Replace("\u200F", "", StringComparison.Ordinal)  // Right-to-Left Mark
                .Replace("\u200E", "", StringComparison.Ordinal)  // Left-to-Right Mark
                .Replace("\u200C", "", StringComparison.Ordinal)  // Zero-Width Non-Joiner
                .Replace("\u200D", "", StringComparison.Ordinal)  // Zero-Width Joiner
                .Replace("\u200B", "", StringComparison.Ordinal)  // Zero-Width Space
                .Replace("\uFEFF", "", StringComparison.Ordinal); // BOM
        }

        private static bool IsExactColorMatch(string? variantColor, string colorFilter)
        {
            if (string.IsNullOrWhiteSpace(variantColor) || string.IsNullOrWhiteSpace(colorFilter))
            {
                return false;
            }

            return string.Equals(
                StripInvisibleChars(variantColor.Trim()),
                StripInvisibleChars(colorFilter.Trim()),
                StringComparison.OrdinalIgnoreCase);
        }

        private static bool MatchesColor(string? variantColor, string colorFilter)
        {
            if (string.IsNullOrWhiteSpace(variantColor) || string.IsNullOrWhiteSpace(colorFilter))
            {
                return false;
            }

            var normalizedVariant = variantColor.Trim();
            if (normalizedVariant.Contains(colorFilter, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            if (ColorAliasDictionary.Aliases.TryGetValue(colorFilter, out var aliasList))
            {
                foreach (var alias in aliasList)
                {
                    if (!string.IsNullOrWhiteSpace(alias) &&
                        normalizedVariant.Contains(alias, StringComparison.OrdinalIgnoreCase))
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        private static int GetColorScore(string? variantColor, string requestedColor)
        {
            if (string.IsNullOrWhiteSpace(requestedColor) || string.IsNullOrWhiteSpace(variantColor))
            {
                return 0;
            }

            if (IsExactColorMatch(variantColor, requestedColor))
            {
                return 3;
            }

            if (HasAliasColorMatch(variantColor, requestedColor))
            {
                return 2;
            }

            return variantColor.Contains(requestedColor, StringComparison.OrdinalIgnoreCase) ? 1 : 0;
        }

        private static bool HasAliasColorMatch(string variantColor, string colorFilter)
        {
            var normalizedVariant = StripInvisibleChars(variantColor);
            var normalizedFilter = StripInvisibleChars(colorFilter);

            if (ColorAliasDictionary.Aliases.TryGetValue(normalizedFilter, out var aliasList))
            {
                foreach (var alias in aliasList)
                {
                    if (!string.IsNullOrWhiteSpace(alias) &&
                        normalizedVariant.Contains(alias, StringComparison.OrdinalIgnoreCase))
                    {
                        return true;
                    }
                }
            }

            if (ColorAliasDictionary.Aliases.TryGetValue(normalizedVariant, out var reverseAliasList))
            {
                foreach (var alias in reverseAliasList)
                {
                    if (!string.IsNullOrWhiteSpace(alias) &&
                        alias.Contains(normalizedFilter, StringComparison.OrdinalIgnoreCase))
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        private static int GetWarrantyScore(ProductShopViewModel product, int? warrantyMonthsRequested, out int? warrantyDelta)
        {
            warrantyDelta = null;
            if (!warrantyMonthsRequested.HasValue)
            {
                return 0;
            }

            var months = ExtractWarrantyMonths(ResolveWarrantyText(product));
            if (!months.HasValue)
            {
                return 0;
            }

            warrantyDelta = Math.Abs(months.Value - warrantyMonthsRequested.Value);
            return months.Value == warrantyMonthsRequested.Value ? 2 : 1;
        }

        private static int GetPartNumberScore(string? partNumber, string? requestedPartNumber)
        {
            if (string.IsNullOrWhiteSpace(partNumber) || string.IsNullOrWhiteSpace(requestedPartNumber))
            {
                return 0;
            }

            if (string.Equals(partNumber.Trim(), requestedPartNumber.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                return 2;
            }

            return partNumber.Contains(requestedPartNumber, StringComparison.OrdinalIgnoreCase) ? 1 : 0;
        }

        private static string ResolveMatchStatus(
            VariantScore selection,
            string requestedColor,
            int? warrantyMonthsRequested,
            string? requestedPartNumber)
        {
            var hasRequests = !string.IsNullOrWhiteSpace(requestedColor)
                              || warrantyMonthsRequested.HasValue
                              || !string.IsNullOrWhiteSpace(requestedPartNumber);

            if (!hasRequests)
            {
                return VariantFallback;
            }

            if (selection.ColorScore >= 3 && selection.WarrantyScore >= 2)
            {
                return VariantExactColorAndWarranty;
            }

            if (selection.PartNumberScore >= 2)
            {
                return VariantPartNumber;
            }

            if (selection.ColorScore >= 3)
            {
                return VariantExactColor;
            }

            return VariantFallback;
        }

        private static bool IsInStock(ProductShopViewModel product)
        {
            if (product.IsInBox)
            {
                return true;
            }

            if (!string.IsNullOrWhiteSpace(product.Status))
            {
                var normalized = product.Status.Trim();

                // out-of-stock first
                if (normalized.Contains("out", StringComparison.OrdinalIgnoreCase))
                {
                    return false;
                }

                // in-stock
                if (normalized.Contains("in", StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            // ✅ تغییر کلیدی: Unknown => OutOfStock
            return false;
        }


        private static string NormalizeToken(string? value)
        {
            return string.IsNullOrWhiteSpace(value) ? string.Empty : value.Trim();
        }

        private static string? ResolveWarrantyText(ProductShopViewModel product)
        {
            return !string.IsNullOrWhiteSpace(product.Warranty) ? product.Warranty : product.Guarantee;
        }

        private static int? ExtractWarrantyMonths(string? warranty)
        {
            if (string.IsNullOrWhiteSpace(warranty))
            {
                return null;
            }

            var normalized = warranty.PersianToEnglish();
            var match = WarrantyMonthsRegex.Match(normalized);
            if (match.Success && int.TryParse(match.Value, out var months) && months > 0)
            {
                return months;
            }

            return null;
        }

        private static string ResolveSource(CrawlRunRequest request, CrawlAttempt attempt)
        {
            if (request.IsSmokeRun)
            {
                return "Smoke";
            }

            return request.Source switch
            {
                CrawlSource.Fixtures => "Fixture",
                CrawlSource.Seeds => "Seed",
                _ => attempt.RobotSheetContext != null ? "GoogleSheet" : "Live"
            };
        }

        private static string ResolveEnvironment(CrawlRunRequest request)
        {
            if (!string.IsNullOrWhiteSpace(request.Environment))
            {
                return request.Environment;
            }

            return Environment.GetEnvironmentVariable("DOTNET_ENVIRONMENT") ?? "Production";
        }

        private static string ResolveUrlHash(CrawlAttempt attempt, string url)
        {
            var normalized = NormalizeUrlForHash(url);
            var hash = attempt.UrlHash;
            if (string.IsNullOrWhiteSpace(hash))
            {
                hash = Hashing.ComputeSha256(normalized);
            }

            if (string.IsNullOrWhiteSpace(hash))
            {
                return string.Empty;
            }

            return hash.Length > UrlHashLength ? hash[..UrlHashLength] : hash;
        }

        private static string NormalizeUrlForHash(string? url)
        {
            if (string.IsNullOrWhiteSpace(url))
            {
                return string.Empty;
            }

            var trimmed = url.Trim();
            var fragmentIndex = trimmed.IndexOf('#');
            if (fragmentIndex >= 0)
            {
                trimmed = trimmed[..fragmentIndex];
            }

            return trimmed.ToLowerInvariant();
        }

        private static string ResolveHost(string? url)
        {
            if (string.IsNullOrWhiteSpace(url))
            {
                return string.Empty;
            }

            return Uri.TryCreate(url, UriKind.Absolute, out var uri) ? uri.Host : string.Empty;
        }

        private static string ResolveSku(CrawlAttempt attempt, ProductShopViewModel? product)
        {
            var sku = attempt.RobotSheetContext?.Row.TapsiShopSku;
            if (!string.IsNullOrWhiteSpace(sku))
            {
                return sku.Trim();
            }

            var partNumber = attempt.RobotSheetContext?.SupplierPartNumber;
            if (!string.IsNullOrWhiteSpace(partNumber))
            {
                return partNumber.Trim();
            }

            if (!string.IsNullOrWhiteSpace(product?.PartNumber))
            {
                return product.PartNumber.Trim();
            }

            return string.Empty;
        }

        private static string ResolveVariantKey(CrawlAttempt attempt, ProductShopViewModel? product)
        {
            if (!string.IsNullOrWhiteSpace(product?.PartNumber))
            {
                return product.PartNumber.Trim();
            }

            var partNumber = attempt.RobotSheetContext?.SupplierPartNumber;
            return string.IsNullOrWhiteSpace(partNumber) ? string.Empty : partNumber.Trim();
        }

        private static decimal? ResolvePriceRaw(ProductShopViewModel? product)
        {
            if (product == null)
            {
                return null;
            }

            if (!IsInStock(product))
            {
                return null;
            }

            var finalPrice = GetFinalPriceValue(product);
            return finalPrice.HasValue && finalPrice.Value > 0 ? finalPrice.Value : null;
        }

        private static string ResolvePriceType(ProductShopViewModel? product)
        {
            if (product == null)
            {
                return "None";
            }

            var finalPrice = GetFinalPriceValue(product);
            if (!finalPrice.HasValue || finalPrice.Value <= 0)
            {
                return "None";
            }

            if (product.Price > finalPrice.Value)
            {
                return "Discounted";
            }

            return "Regular";
        }

        private static string ResolveStock(ProductShopViewModel? product)
        {
            if (product == null || string.IsNullOrWhiteSpace(product.Status))
            {
                return "Unknown";
            }

            var normalized = product.Status.Trim();
            if (normalized.Contains("out", StringComparison.OrdinalIgnoreCase))
            {
                return "OutOfStock";
            }

            if (normalized.Contains("in", StringComparison.OrdinalIgnoreCase))
            {
                return "InStock";
            }

            return "Unknown";
        }

        private static string ResolveOutcome(CrawlAttempt attempt, CrawlParseResult parseResult)
        {
            if (!attempt.ShouldCrawl)
            {
                return "Skipped";
            }

            if (parseResult.FetchResult.IsSuccess && parseResult.IsSuccess)
            {
                return "Success";
            }

            return "Failed";
        }

        private static ErrorInfo MapError(CrawlParseResult parseResult)
        {
            if (parseResult.FetchResult.IsSuccess && parseResult.IsSuccess)
            {
                return new ErrorInfo(string.Empty, string.Empty, "None", string.Empty);
            }

            var warnings = parseResult.Warnings ?? Array.Empty<string>();
            var message = ResolveErrorMessage(parseResult, warnings);
            var messageShort = SanitizeMessage(message);
            var lower = messageShort.ToLowerInvariant();

            if (ContainsTokenExpired(lower))
            {
                return new ErrorInfo("TokenExpired", "E_AUTH_EXPIRED", "None", messageShort);
            }

            if (ContainsAuthRequired(lower) || parseResult.FetchResult.HttpStatusCode == 401)
            {
                return new ErrorInfo("AuthRequired", "E_AUTH_REQUIRED", "None", messageShort);
            }

            if (ContainsRedirectLoop(lower))
            {
                return new ErrorInfo("RedirectLoop", "E_REDIRECT_LOOP", "RedirectLoop", messageShort);
            }

            var captchaHint = ResolveCaptchaHint(lower);
            if (!string.IsNullOrWhiteSpace(captchaHint))
            {
                return new ErrorInfo("BlockedByCaptcha", "E_BLOCKED", captchaHint, messageShort);
            }

            if (!parseResult.FetchResult.IsSuccess)
            {
                return MapFetchError(parseResult.FetchResult.ErrorType, parseResult.FetchResult.HttpStatusCode, messageShort);
            }

            return MapParseError(warnings, messageShort);
        }

        private static ErrorInfo MapFetchError(CrawlErrorType errorType, int? httpStatusCode, string messageShort)
        {
            if (errorType == CrawlErrorType.Timeout)
            {
                return new ErrorInfo("Timeout", "E_TIMEOUT", "None", messageShort);
            }

            if (errorType == CrawlErrorType.Network)
            {
                return new ErrorInfo("DnsOrNetwork", "E_NETWORK", "None", messageShort);
            }

            if (errorType == CrawlErrorType.Blocked)
            {
                var hint = ResolveCaptchaHint(messageShort.ToLowerInvariant());
                return new ErrorInfo("BlockedByCaptcha", "E_BLOCKED", string.IsNullOrWhiteSpace(hint) ? "None" : hint, messageShort);
            }

            if (errorType == CrawlErrorType.Http && httpStatusCode.HasValue)
            {
                var statusCode = httpStatusCode.Value;
                if (statusCode == 429)
                {
                    return new ErrorInfo("Http429", "E429", "429", messageShort);
                }

                if (statusCode == 403)
                {
                    return new ErrorInfo("Http403", "E403", "403", messageShort);
                }

                if (statusCode >= 500 && statusCode <= 599)
                {
                    return new ErrorInfo("Http5xx", "E_HTTP_5XX", "None", messageShort);
                }

                if (statusCode >= 400 && statusCode <= 499)
                {
                    return new ErrorInfo("Http4xxOther", "E_HTTP_4XX", "None", messageShort);
                }
            }

            if (errorType == CrawlErrorType.Parse)
            {
                return new ErrorInfo("ParseMiss", "E_PARSE_MISS", "None", messageShort);
            }

            return new ErrorInfo("Unknown", "E_UNKNOWN", "None", messageShort);
        }

        private static ErrorInfo MapParseError(IReadOnlyList<string> warnings, string messageShort)
        {
            var normalized = string.Join(" ", warnings).ToLowerInvariant();
            if (normalized.Contains("price-missing", StringComparison.OrdinalIgnoreCase) ||
                normalized.Contains("no-price", StringComparison.OrdinalIgnoreCase))
            {
                return new ErrorInfo("NoPriceOnPage", "E_PARSE_PRICE", "None", messageShort);
            }

            return new ErrorInfo("ParseMiss", "E_PARSE_MISS", "None", messageShort);
        }

        private static string ResolveErrorMessage(CrawlParseResult parseResult, IReadOnlyList<string> warnings)
        {
            var message = parseResult.FetchResult.ErrorMessage;
            if (!string.IsNullOrWhiteSpace(message))
            {
                return message;
            }

            if (warnings.Count > 0 && !string.IsNullOrWhiteSpace(warnings[0]))
            {
                return warnings[0];
            }

            return string.Empty;
        }

        private static string SanitizeMessage(string? message)
        {
            if (string.IsNullOrWhiteSpace(message))
            {
                return string.Empty;
            }

            var cleaned = message.Replace("\r", " ").Replace("\n", " ").Trim();
            if (cleaned.Length > 180)
            {
                cleaned = cleaned[..180];
            }

            return cleaned;
        }

        private static string ResolveCaptchaHint(string lowerMessage)
        {
            if (string.IsNullOrWhiteSpace(lowerMessage))
            {
                return string.Empty;
            }

            if (lowerMessage.Contains("cloudflare", StringComparison.OrdinalIgnoreCase))
            {
                return "Cloudflare";
            }

            if (lowerMessage.Contains("captcha", StringComparison.OrdinalIgnoreCase))
            {
                return "Captcha";
            }

            return string.Empty;
        }

        private static bool ContainsTokenExpired(string lowerMessage)
        {
            return lowerMessage.Contains("token", StringComparison.OrdinalIgnoreCase) &&
                   lowerMessage.Contains("expire", StringComparison.OrdinalIgnoreCase);
        }

        private static bool ContainsAuthRequired(string lowerMessage)
        {
            return lowerMessage.Contains("unauthorized", StringComparison.OrdinalIgnoreCase) ||
                   lowerMessage.Contains("auth required", StringComparison.OrdinalIgnoreCase) ||
                   lowerMessage.Contains("authentication", StringComparison.OrdinalIgnoreCase) ||
                   lowerMessage.Contains("login", StringComparison.OrdinalIgnoreCase);
        }

        private static bool ContainsRedirectLoop(string lowerMessage)
        {
            return lowerMessage.Contains("redirect", StringComparison.OrdinalIgnoreCase) &&
                   (lowerMessage.Contains("loop", StringComparison.OrdinalIgnoreCase) ||
                    lowerMessage.Contains("too many", StringComparison.OrdinalIgnoreCase));
        }

        private static DateTimeOffset? EnsureUtc(DateTime timestamp)
        {
            if (timestamp == default)
            {
                return null;
            }

            if (timestamp.Kind == DateTimeKind.Utc)
            {
                return new DateTimeOffset(timestamp);
            }

            var utc = timestamp.Kind == DateTimeKind.Unspecified
                ? DateTime.SpecifyKind(timestamp, DateTimeKind.Utc)
                : timestamp.ToUniversalTime();

            return new DateTimeOffset(utc);
        }

        private sealed record VariantScore(
            ProductShopViewModel Product,
            int Index,
            int TotalScore,
            int ColorScore,
            int WarrantyScore,
            int PartNumberScore,
            int? WarrantyDelta,
            long? Price);

        private sealed record QaVariantSelection(ProductShopViewModel? Product, string Status);

        private sealed record ErrorInfo(string ErrorType, string ErrorCode, string BlockedHint, string ErrorMessageShort);
    }
}
