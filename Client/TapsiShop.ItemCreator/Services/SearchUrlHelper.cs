using System;
using System.Collections.Generic;
using TapsiShop.ItemCreator.Models;

namespace TapsiShop.ItemCreator.Services
{
    internal static class SearchUrlHelper
    {
        public static Dictionary<string, string> ParseQueryParameters(string query)
        {
            var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

            if (string.IsNullOrWhiteSpace(query))
            {
                return result;
            }

            var trimmed = query.TrimStart('?');
            var pairs = trimmed.Split('&', StringSplitOptions.RemoveEmptyEntries);

            foreach (var pair in pairs)
            {
                var parts = pair.Split('=', 2, StringSplitOptions.None);
                if (parts.Length == 0 || string.IsNullOrWhiteSpace(parts[0]))
                {
                    continue;
                }

                var key = Uri.UnescapeDataString(parts[0]);
                var value = parts.Length > 1 ? Uri.UnescapeDataString(parts[1]) : string.Empty;
                result[key] = value;
            }

            return result;
        }

        public static List<string> ExtractDelimitedIds(string? raw, bool trimHierarchySuffix)
        {
            var results = new List<string>();
            if (string.IsNullOrWhiteSpace(raw))
            {
                return results;
            }

            var parts = raw.Split(',', StringSplitOptions.RemoveEmptyEntries);
            foreach (var part in parts)
            {
                var value = part.Trim();
                if (trimHierarchySuffix)
                {
                    var separatorIndex = value.IndexOf("__", StringComparison.Ordinal);
                    if (separatorIndex > 0)
                    {
                        value = value.Substring(0, separatorIndex);
                    }
                }

                if (!string.IsNullOrWhiteSpace(value))
                {
                    results.Add(value);
                }
            }

            return results;
        }

        public static TapsiShopSearchRequest BuildSearchRequestFromQuery(
            IReadOnlyDictionary<string, string> filters,
            string searchUrl,
            int pageSize)
        {
            if (filters == null)
            {
                throw new ArgumentNullException(nameof(filters));
            }

            filters.TryGetValue("categories", out var categoriesRaw);
            filters.TryGetValue("brands", out var brandsRaw);

            return new TapsiShopSearchRequest
            {
                CategoryIds = ExtractDelimitedIds(categoriesRaw, trimHierarchySuffix: true),
                BrandIds = ExtractDelimitedIds(brandsRaw, trimHierarchySuffix: false),
                Term = DetermineTerm(filters),
                FinalExpressDeterminations = new List<string>(),
                AttributeFilters = new List<object>(),
                CollectionId = null,
                StoreId = null,
                CanDeliverInPerson = false,
                IsPurchaseCouponOnly = false,
                PageSize = pageSize,
                PageNumber = 1,
                SearchOption = 3,
                OriginalSearchUrl = searchUrl
            };
        }

        public static string DetermineTerm(IReadOnlyDictionary<string, string> filters)
        {
            if (filters.TryGetValue("term", out var explicitTerm) && !string.IsNullOrWhiteSpace(explicitTerm))
            {
                return explicitTerm;
            }

            if (filters.TryGetValue("title", out var titleValue))
            {
                return titleValue ?? string.Empty;
            }

            return string.Empty;
        }
    }
}
