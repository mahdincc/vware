using System;
using Domains.Models.Calculator;

namespace VWare.Calculator.Service.Infrastructure
{
    /// <summary>
    /// موتور محاسبه قیمت پیشنهادی برای محصولات اسنپ‌شاپ.
    /// ورودی: SnappShopPricingInput
    /// خروجی: SnappShopPricingResult
    /// </summary>
    public sealed class SnappShopPricingEngine
    {
        /// <summary>
        /// محاسبه قیمت پیشنهادی برای یک محصول اسنپ‌شاپ.
        /// </summary>
        /// <param name="input">ورودی موتور قیمت‌گذاری</param>
        /// <param name="commissionPercent">درصد کمیسیون مارکت‌پلیس (۰–۱۰۰)</param>
        /// <param name="paymentFeePercent">درصد کارمزد پرداخت (۰–۱۰۰)</param>
        /// <param name="deliveryCost">هزینه ارسال (تومان)</param>
        public SnappShopPricingResult Calculate(
            SnappShopPricingInput input,
            decimal commissionPercent,
            decimal paymentFeePercent,
            decimal deliveryCost)
        {
            if (input is null)
                throw new ArgumentNullException(nameof(input));

            if (input.PurchaseCost <= 0m)
            {
                return new SnappShopPricingResult(
                    ProductNumber: input.ProductNumber,
                    RecommendedPrice: 0m,
                    ShouldUpdate: false,
                    Reason: "PurchaseCost is zero or negative.",
                    DeltaPercent: 0m
                );
            }

            // نرخ‌ها (۰ تا ۱)
            var commissionRate = commissionPercent / 100m;
            var paymentRate = paymentFeePercent / 100m;
            var totalRate = commissionRate + paymentRate;

            if (totalRate >= 1m)
            {
                // یعنی عملاً کل مبلغ (یا بیشتر) کمیسیون می‌شود؛ محاسبه منطقی نیست
                return new SnappShopPricingResult(
                    ProductNumber: input.ProductNumber,
                    RecommendedPrice: 0m,
                    ShouldUpdate: false,
                    Reason: "Invalid commission/payment rates (>= 100%).",
                    DeltaPercent: 0m
                );
            }

            // قیمت پایه با حداقل مارژین
            var basePrice = input.PurchaseCost * (1m + input.MinMarginPercent / 100m);
            var withDelivery = basePrice + deliveryCost;

            // قیمت پیشنهادی قبل از محدودیت‌ها
            var recommended = withDelivery / (1m - totalRate);

            // احترام به MinPrice / MaxPrice اگر در کانفیگ تنظیم شده باشند
            if (input.MinPrice is not null && recommended < input.MinPrice.Value)
                recommended = input.MinPrice.Value;

            if (input.MaxPrice is not null && recommended > input.MaxPrice.Value)
                recommended = input.MaxPrice.Value;

            // رُند کردن به نزدیک‌ترین 100 تومان
            var roundedRecommended = RoundToNearest(recommended, 100m);

            // انحراف نسبت به قیمت فعلی مارکت
            decimal deltaPercent = 0m;
            if (input.CurrentMarketplacePrice > 0m)
            {
                deltaPercent =
                    (roundedRecommended - input.CurrentMarketplacePrice)
                    / input.CurrentMarketplacePrice * 100m;
            }

            // TODO: این آستانه را بعداً می‌توانی از تنظیمات بخوانی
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
        /// رُند کردن مقدار به نزدیک‌ترین مضربِ step (مثلاً 100، 1000 و ...).
        /// </summary>
        private static decimal RoundToNearest(decimal value, decimal step)
        {
            if (step <= 0m)
                return value;

            var ratio = value / step;
            var roundedRatio = Math.Round(ratio, 0, MidpointRounding.AwayFromZero);
            return roundedRatio * step;
        }
    }
}
