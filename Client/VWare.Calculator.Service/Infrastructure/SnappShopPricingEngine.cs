using System;
using Domains.Models.Calculator;

namespace VWare.Calculator.Service.Infrastructure
{
    public class SnappShopPricingEngine
    {
        /// <summary>
        /// محاسبه قیمت پیشنهادی برای یک محصول اسنپ‌شاپ
        /// این نسخه وابستگی مستقیم به تایپ SnappShopPricingInput ندارد
        /// فقط انتظار دارد input این پراپرتی‌ها را داشته باشد:
        ///   ProductNumber, PurchaseCost, MinMarginPercent,
        ///   MinPrice, MaxPrice, CurrentMarketplacePrice
        /// </summary>
        public SnappShopPricingResult Calculate(
            dynamic input,
            decimal commissionPercent,
            decimal paymentFeePercent,
            decimal deliveryCost)
        {
            if (input == null)
                throw new ArgumentNullException(nameof(input));

            decimal purchaseCost = (decimal)input.PurchaseCost;
            if (purchaseCost <= 0)
            {
                return new SnappShopPricingResult(
                    ProductNumber: (long)input.ProductNumber,
                    RecommendedPrice: 0m,
                    ShouldUpdate: false,
                    Reason: "PurchaseCost is zero or negative.",
                    DeltaPercent: 0m
                );
            }

            decimal minMarginPercent = (decimal)input.MinMarginPercent;
            decimal? minPrice = HasProperty(input, "MinPrice") ? (decimal?)input.MinPrice : null;
            decimal? maxPrice = HasProperty(input, "MaxPrice") ? (decimal?)input.MaxPrice : null;
            decimal currentMarketplacePrice =
                HasProperty(input, "CurrentMarketplacePrice")
                    ? (decimal)input.CurrentMarketplacePrice
                    : 0m;

            // نرخ‌ها (۰ تا ۱)
            var commissionRate = commissionPercent / 100m;
            var paymentRate = paymentFeePercent / 100m;
            var totalRate = commissionRate + paymentRate;

            if (totalRate >= 1m)
            {
                return new SnappShopPricingResult(
                    ProductNumber: (long)input.ProductNumber,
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

            // رُند کردن به نزدیک‌ترین 100 تومان
            var roundedRecommended = RoundToNearest(recommended, 100m);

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
                ProductNumber: (long)input.ProductNumber,
                RecommendedPrice: roundedRecommended,
                ShouldUpdate: shouldUpdate,
                Reason: reason,
                DeltaPercent: deltaPercent
            );
        }

        /// <summary>
        /// رُند کردن مقدار به نزدیک‌ترین مضربِ step (مثلاً 100، 1000 و ...)
        /// </summary>
        private static decimal RoundToNearest(decimal value, decimal step)
        {
            if (step <= 0m)
                return value;

            var ratio = value / step;
            var roundedRatio = Math.Round(ratio, 0, MidpointRounding.AwayFromZero);
            return roundedRatio * step;
        }

        /// <summary>
        /// چک می‌کند آیا پراپرتی مورد نظر روی آبجکت وجود دارد یا نه
        /// </summary>
        private static bool HasProperty(object obj, string propertyName)
        {
            return obj.GetType().GetProperty(propertyName) != null;
        }
    }
}
