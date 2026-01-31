using System;
using System.Threading;
using System.Threading.Tasks;
using Application.Persistence;
using Domains;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using VWare.Crawler.Service.Domain;

namespace VWare.Crawler.Service.Sinks
{
    /// <summary>
    /// Resolves or creates a VWareProductVariant from crawl data.
    /// Lookup chain: URL match → VendorKey+VariantKey match → Create new.
    /// </summary>
    public sealed class VariantResolver
    {
        private readonly ApplicationDbContext _dbContext;
        private readonly ILogger<VariantResolver> _logger;

        public VariantResolver(
            ApplicationDbContext dbContext,
            ILogger<VariantResolver> logger)
        {
            _dbContext = dbContext;
            _logger = logger;
        }

        public async Task<VWareProductVariant> ResolveOrCreateAsync(
            NewSchemaInput input,
            CancellationToken cancellationToken)
        {
            // 1. Try find by existing SupplierOffer URL match
            var existingOffer = await _dbContext.SupplierOffers
                .Include(o => o.VWareProductVariant)
                .FirstOrDefaultAsync(
                    o => o.Link == input.SupplierUrl,
                    cancellationToken);

            if (existingOffer?.VWareProductVariant != null)
            {
                return existingOffer.VWareProductVariant;
            }

            // 2. Try find by ProductAlias (VendorKey as GoogleSheet alias)
            if (!string.IsNullOrEmpty(input.VendorKey))
            {
                var alias = await _dbContext.ProductAliases
                    .Include(a => a.Variant)
                    .FirstOrDefaultAsync(
                        a => a.AliasType == "VendorKey" && a.ExternalId == input.VendorKey,
                        cancellationToken);

                if (alias?.Variant != null)
                {
                    return alias.Variant;
                }
            }

            // 3. Try find by VendorKey + VariantKey on existing product
            var variantKey = BuildVariantKey(input);

            if (!string.IsNullOrEmpty(input.VendorKey))
            {
                var existingProduct = await _dbContext.VWareProducts
                    .Include(p => p.Variants)
                    .FirstOrDefaultAsync(
                        p => p.VendorKey == input.VendorKey,
                        cancellationToken);

                if (existingProduct != null)
                {
                    var existingVariant = await _dbContext.VWareProductVariants
                        .FirstOrDefaultAsync(
                            v => v.ProductId == existingProduct.Id && v.VariantKey == variantKey,
                            cancellationToken);

                    if (existingVariant != null)
                    {
                        return existingVariant;
                    }

                    // Product exists but variant is new
                    var newVariant = CreateVariant(existingProduct.Id, input, variantKey);
                    _dbContext.VWareProductVariants.Add(newVariant);
                    await _dbContext.SaveChangesAsync(cancellationToken);

                    _logger.LogInformation(
                        "Created new variant {VariantId} for existing product {ProductId} (VendorKey={VendorKey}, VariantKey={VariantKey})",
                        newVariant.Id, existingProduct.Id, input.VendorKey, variantKey);

                    return newVariant;
                }
            }

            // 4. Create new Product + Variant + Alias
            var product = new VWareProduct
            {
                VendorKey = input.VendorKey,
                Title = input.Title,
                TitleEn = input.TitleEn,
                Brand = input.Brand,
                CategoryKey = input.Category,
                IsActive = true
            };
            _dbContext.VWareProducts.Add(product);

            var variant = CreateVariant(product.Id, input, variantKey);
            _dbContext.VWareProductVariants.Add(variant);

            // Create alias for future lookups
            if (!string.IsNullOrEmpty(input.VendorKey))
            {
                _dbContext.ProductAliases.Add(new ProductAlias
                {
                    VariantId = variant.Id,
                    AliasType = "VendorKey",
                    ExternalId = input.VendorKey
                });
            }

            await _dbContext.SaveChangesAsync(cancellationToken);

            _logger.LogInformation(
                "Created new product {ProductId} + variant {VariantId} (VendorKey={VendorKey}, VariantKey={VariantKey})",
                product.Id, variant.Id, input.VendorKey ?? "(null)", variantKey);

            return variant;
        }

        private static VWareProductVariant CreateVariant(Guid productId, NewSchemaInput input, string variantKey)
        {
            return new VWareProductVariant
            {
                ProductId = productId,
                ColorKey = input.ColorKey,
                ColorDisplay = input.ColorDisplay,
                WarrantyMonths = input.WarrantyMonths,
                VariantKey = variantKey,
                IsActive = true
            };
        }

        private static string BuildVariantKey(NewSchemaInput input)
        {
            var color = input.ColorKey ?? "default";
            var warranty = input.WarrantyMonths?.ToString() ?? "none";
            return $"{color}|{warranty}";
        }
    }
}
