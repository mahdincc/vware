using System.Text.RegularExpressions;
using Application.Persistence;
using Domains;
using GiliX.Common;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace VWare.Crawler.Service.Persistence
{
    public sealed class CanonicalVariantResolver
    {
        private static readonly Regex WarrantyMonthsRegex = new(@"\d+", RegexOptions.Compiled);

        private readonly ApplicationDbContext _dbContext;
        private readonly ILogger<CanonicalVariantResolver> _logger;
        private Dictionary<(Guid ProductId, string VariantKey), VWareProductVariant>? _variantCache;

        public CanonicalVariantResolver(ApplicationDbContext dbContext, ILogger<CanonicalVariantResolver> logger)
        {
            _dbContext = dbContext;
            _logger = logger;
        }

        public async Task<VWareProductVariant?> ResolveOrCreateVariantAsync(
            string? vendorKey,
            string? title,
            string? brand,
            string? category,
            string? color,
            string? warranty)
        {
            var normalizedVendorKey = NormalizeForComparison(vendorKey);
            var normalizedTitle = NormalizeForComparison(title);
            var normalizedBrand = NormalizeForComparison(brand);
            var normalizedCategory = NormalizeForComparison(category);
            var normalizedColor = NormalizeVariantPart(color);
            var warrantyMonths = ExtractWarrantyMonths(warranty);
            var variantKey = BuildVariantKey(normalizedColor, warrantyMonths);

            var normalizedVendorKeyUpper = normalizedVendorKey.ToUpperInvariant();
            var normalizedTitleUpper = normalizedTitle.ToUpperInvariant();
            var normalizedBrandUpper = normalizedBrand.ToUpperInvariant();
            var normalizedCategoryUpper = normalizedCategory.ToUpperInvariant();
            var normalizedVariantKeyUpper = variantKey.ToUpperInvariant();

            var existingProduct = await _dbContext.VWareProducts
                .FirstOrDefaultAsync(p =>
                    (p.VendorKey ?? string.Empty).ToUpper() == normalizedVendorKeyUpper &&
                    (p.Title ?? string.Empty).ToUpper() == normalizedTitleUpper &&
                    (p.Brand ?? string.Empty).ToUpper() == normalizedBrandUpper &&
                    (p.CategoryKey ?? string.Empty).ToUpper() == normalizedCategoryUpper);

            if (existingProduct == null)
            {
                existingProduct = new VWareProduct
                {
                    VendorKey = NormalizeVendorKeyForStorage(vendorKey),
                    Title = normalizedTitle,
                    Brand = normalizedBrand,
                    CategoryKey = normalizedCategory,
                    IsActive = true
                };
                _dbContext.VWareProducts.Add(existingProduct);
                _logger.LogInformation(
                    "Created canonical product. Title={Title} Brand={Brand} Category={Category} VendorKey={VendorKey}",
                    normalizedTitle,
                    normalizedBrand,
                    normalizedCategory,
                    vendorKey);
            }

            _variantCache ??= new Dictionary<(Guid ProductId, string VariantKey), VWareProductVariant>();
            var cacheKey = (existingProduct.Id, normalizedVariantKeyUpper);
            if (_variantCache.TryGetValue(cacheKey, out var cachedVariant))
            {
                return cachedVariant;
            }

            var trackedVariant = _dbContext.VWareProductVariants.Local.FirstOrDefault(v =>
                v.ProductId == existingProduct.Id &&
                string.Equals((v.VariantKey ?? string.Empty).ToUpperInvariant(), normalizedVariantKeyUpper, StringComparison.Ordinal));

            if (trackedVariant != null)
            {
                _variantCache[cacheKey] = trackedVariant;
                return trackedVariant;
            }

            var existingVariant = await _dbContext.VWareProductVariants
                .FirstOrDefaultAsync(v =>
                    v.ProductId == existingProduct.Id &&
                    (v.VariantKey ?? string.Empty).ToUpper() == normalizedVariantKeyUpper);

            if (existingVariant == null)
            {
                existingVariant = new VWareProductVariant
                {
                    ProductId = existingProduct.Id,
                    Product = existingProduct,
                    ColorKey = normalizedColor,
                    VariantKey = variantKey,
                    WarrantyMonths = warrantyMonths,
                    IsActive = true
                };
                _dbContext.VWareProductVariants.Add(existingVariant);
                _logger.LogInformation(
                    "Created canonical variant. ProductId={ProductId} VariantKey={VariantKey}",
                    existingProduct.Id,
                    variantKey);
            }

            _variantCache[cacheKey] = existingVariant;
            return existingVariant;
        }

        public async Task SaveChangesHandlingVariantConflictsAsync()
        {
            while (true)
            {
                try
                {
                    await _dbContext.SaveChangesAsync();
                    return;
                }
                catch (DbUpdateException dbUpdateEx) when (IsSqlUniqueConstraintViolation(dbUpdateEx))
                {
                    if (!await TryResolveVariantConflictsAsync())
                    {
                        throw;
                    }
                }
            }
        }

        private static bool IsSqlUniqueConstraintViolation(DbUpdateException dbUpdateEx)
        {
            return dbUpdateEx.InnerException is SqlException sqlEx &&
                   (sqlEx.Number == 2601 || sqlEx.Number == 2627);
        }

        private async Task<bool> TryResolveVariantConflictsAsync()
        {
            var addedVariantEntries = _dbContext.ChangeTracker
                .Entries<VWareProductVariant>()
                .Where(e => e.State == EntityState.Added)
                .ToList();

            if (addedVariantEntries.Count == 0)
            {
                return false;
            }

            var resolvedAny = false;
            foreach (var entry in addedVariantEntries)
            {
                var variantKeyUpper = (entry.Entity.VariantKey ?? string.Empty).ToUpperInvariant();
                if (string.IsNullOrWhiteSpace(variantKeyUpper))
                {
                    continue;
                }

                var existingVariant = await _dbContext.VWareProductVariants
                    .AsNoTracking()
                    .FirstOrDefaultAsync(v =>
                        v.ProductId == entry.Entity.ProductId &&
                        (v.VariantKey ?? string.Empty).ToUpper() == variantKeyUpper);

                if (existingVariant == null)
                {
                    continue;
                }

                entry.State = EntityState.Detached;
                _dbContext.Entry(existingVariant).State = EntityState.Unchanged;

                _variantCache ??= new Dictionary<(Guid ProductId, string VariantKey), VWareProductVariant>();
                var cacheKey = (existingVariant.ProductId, variantKeyUpper);
                _variantCache[cacheKey] = existingVariant;
                resolvedAny = true;
            }

            return resolvedAny;
        }

        private static string NormalizeForComparison(string? value)
        {
            return string.IsNullOrWhiteSpace(value) ? string.Empty : value.Trim();
        }

        private static string NormalizeVariantPart(string? value)
        {
            return string.IsNullOrWhiteSpace(value) ? "unknown" : value.Trim();
        }

        private static string BuildVariantKey(string colorKey, int? warrantyMonths)
        {
            var warrantyText = warrantyMonths.HasValue ? warrantyMonths.Value.ToString() : "none";
            return $"{colorKey.ToLowerInvariant()}|{warrantyText}";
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

        private static string NormalizeVendorKeyForStorage(string? vendorKey)
        {
            return string.IsNullOrWhiteSpace(vendorKey) ? string.Empty : vendorKey.Trim();
        }
    }
}
