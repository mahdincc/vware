using System;
using System.Collections.Generic;
using TapsiShop.ItemCreator.Models;

namespace TapsiShop.ItemCreator.Services
{
    public static class TapsiShopSiblingMapper
    {
        public static IReadOnlyList<TapsiShopSibling> Map(
            SiblingsDetailsDto dto,
            string currentSimpleProductId)
        {
            if (dto?.Data == null || dto.Data.Count == 0)
            {
                return Array.Empty<TapsiShopSibling>();
            }

            var result = new List<TapsiShopSibling>(dto.Data.Count);
            foreach (var item in dto.Data)
            {
                if (string.IsNullOrWhiteSpace(item.ProductId))
                {
                    continue;
                }

                var chosenPrice = item.MaximumPrice > 0 ? item.MaximumPrice : item.MinimumPrice;
                var sibling = new TapsiShopSibling
                {
                    SimpleProductId = item.ProductId,
                    Sku = null,
                    Title = item.ProductName,
                    Price = chosenPrice > 0 ? (long?)Math.Round(chosenPrice, MidpointRounding.AwayFromZero) : null,
                    IsCurrent = string.Equals(item.ProductId, currentSimpleProductId, StringComparison.Ordinal),
                    VariantSummary = BuildVariantSummary(item)
                };

                result.Add(sibling);
            }

            return result;
        }

        private static string? BuildVariantSummary(SiblingsDataDto item)
        {
            // For now, keep it simple; future work can parse multiplicationEffectiveAttributes.
            return string.IsNullOrWhiteSpace(item.ProductName) ? null : item.ProductName;
        }
    }
}
