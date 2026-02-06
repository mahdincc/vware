using System;
using Domains.Models.Calculator;

namespace VWare.Calculator.Service.Infrastructure
{
    public class SnappShopPricingEngine
    {
        /// <summary>
        /// محاسبه قیمت پیشنهادی برای یک محصول اسنپ‌شاپ
        /// </summary>
        public SnappShopPricingResult Calculate(
            SnappShopPricingInput input,
            decimal commissionPercent,
            decimal paymentFeePercent,
            decimal deliveryCost,
            decimal roundPriceUnit = 1000m)
        {
            if (input == null)
                throw new ArgumentNullException(nameof(input));

            decimal purchaseCost = input.PurchaseCost;
            if (purchaseCost <= 0)
            {
                return new SnappShopPricingResult(
                    ProductNumber: input.ProductNumber,
                    RecommendedPrice: 0m,
                    ShouldUpdate: false,
                    Reason: "PurchaseCost is zero or negative.",
                    DeltaPercent: 0m
                );
            }

            decimal minMarginPercent = input.MinMarginPercent;
            decimal? minPrice = input.MinPrice;
            decimal? maxPrice = input.MaxPrice;
            decimal currentMarketplacePrice = input.CurrentMarketplacePrice;

            // نرخ‌ها (۰ تا ۱)
            var commissionRate = commissionPercent / 100m;
            var paymentRate = paymentFeePercent / 100m;
            var totalRate = commissionRate + paymentRate;

            if (totalRate >= 1m)
            {
                return new SnappShopPricingResult(
                    ProductNumber: input.ProductNumber,
                    RecommendedPrice: 0m,
                    ShouldUpdate: false,
                    Reason: "Invalid commission/payment rates (>= 100%).",
                    DeltaPercent: 0m
                );
            }

            // قیمت پایه با حداقل مارژین
            var basePrice = purchaseCost * (1m + minMarginPercent / 100m);
            var withDelivery = basePrice + deliveryCost;

            var recommended = withDelivery / (1m - totalRate);

            // احترام به MinPrice / MaxPrice
            if (minPrice.HasValue && recommended < minPrice.Value)
                recommended = minPrice.Value;

            if (maxPrice.HasValue && recommended > maxPrice.Value)
                recommended = maxPrice.Value;

            // رُند کردن
            var roundedRecommended = RoundToNearest(recommended, roundPriceUnit);

            decimal deltaPercent = 0m;
            if (currentMarketplacePrice > 0m)
            {
                deltaPercent =
                    (roundedRecommended - currentMarketplacePrice)
                    / currentMarketplacePrice * 100m;
            }

            const decimal thresholdPercent = 2.5m;
            var shouldUpdate = Math.Abs(deltaPercent) > thresholdPercent;

            var reason = shouldUpdate
                ? $"Price deviation {deltaPercent:F2}% exceeds threshold {thresholdPercent}%."
                : $"Deviation {deltaPercent:F2}% within threshold {thresholdPercent}%.";

            return new SnappShopPricingResult(
                ProductNumber: input.ProductNumber,
                RecommendedPrice: roundedRecommended,
                ShouldUpdate: shouldUpdate,
                Reason: reason,
                DeltaPercent: deltaPercent
            );
        }

        /// <summary>
        /// رُند کردن مقدار به نزدیک‌ترین مضربِ step (مثلاً 100، 1000 و ...)
        /// Uses Math.Floor for consistency with Engine.cs and BuyBox rounding.
        /// </summary>
        private static decimal RoundToNearest(decimal value, decimal step)
        {
            if (step <= 0m)
                return value;

            var ratio = value / step;
            var roundedRatio = Math.Floor(ratio);
            return roundedRatio * step;
        }
    }
}
