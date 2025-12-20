using System;
using System.Collections.Generic;
using VWare.Crawler.Service.Domain;

namespace VWare.Crawler.Service.Diagnostics
{
    public static class FixtureExpectationValidator
    {
        public static IReadOnlyList<string> Validate(NormalizedOffer offer, FixtureExpected expected)
        {
            var warnings = new List<string>();

            if (!string.IsNullOrWhiteSpace(expected.Title) &&
                !string.Equals(expected.Title.Trim(), offer.Title?.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                warnings.Add("expected-title-mismatch");
            }

            if (!string.IsNullOrWhiteSpace(expected.Brand) &&
                !string.Equals(expected.Brand.Trim(), offer.Brand?.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                warnings.Add("expected-brand-mismatch");
            }

            if (expected.Price.HasValue && offer.Price.HasValue && expected.Price.Value != offer.Price.Value)
            {
                warnings.Add("expected-price-mismatch");
            }

            if (!string.IsNullOrWhiteSpace(expected.Currency) &&
                !string.Equals(expected.Currency.Trim(), offer.Currency?.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                warnings.Add("expected-currency-mismatch");
            }

            if (!string.IsNullOrWhiteSpace(expected.StockStatus) &&
                !string.Equals(expected.StockStatus.Trim(), offer.StockStatus?.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                warnings.Add("expected-stock-mismatch");
            }

            if (!string.IsNullOrWhiteSpace(expected.VariantKey) &&
                !string.Equals(expected.VariantKey.Trim(), offer.VariantKey?.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                warnings.Add("expected-variantkey-mismatch");
            }

            return warnings;
        }
    }
}
