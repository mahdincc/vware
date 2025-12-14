using System;
using Microsoft.Extensions.Options;
using Serilog;
using Viravin.TapsiShop.Service.Core.Models;
using Viravin.TapsiShop.Service.Options;
using ILogger = Serilog.ILogger;

namespace Viravin.TapsiShop.Service.Core
{
    public class TapsiPricingEngine : ITapsiPricingEngine
    {
        private readonly IOptions<TapsiPricingOptions> _options;
        private readonly ILogger _logger = Log.ForContext<TapsiPricingEngine>();
        private readonly CategoryPricingProfile _defaultProfile;

        public TapsiPricingEngine(
            IOptions<TapsiPricingOptions> options,
            IOptions<TapsiCategoryPricingOptions> categoryPricingOptions)
        {
            _options = options ?? throw new ArgumentNullException(nameof(options));
            if (categoryPricingOptions == null)
            {
                throw new ArgumentNullException(nameof(categoryPricingOptions));
            }

            _defaultProfile = categoryPricingOptions.Value.DefaultProfile ?? new CategoryPricingProfile();
        }

        public TapsiPricingResult? Calculate(TapsiPricingInput input)
        {
            if (input == null)
            {
                throw new ArgumentNullException(nameof(input));
            }

            var options = _options.Value;

            if (!options.Enabled)
            {
                _logger.Warning("Tapsi price calculation skipped because pricing is disabled. SKU={Sku}", input.Sku);
                return null;
            }

            var cost = input.SupplierPriceRial;
            if (cost <= 0)
            {
                _logger.Warning("Tapsi price calculation skipped because supplier price is not positive. SKU={Sku}, SupplierPrice={SupplierPrice}", input.Sku, cost);
                return null;
            }

            var step = options.RoundingStepRial <= 0 ? 1m : options.RoundingStepRial;

            var profile = input.CategoryProfile ?? _defaultProfile;
            var infrastructureFee = cost * (profile.InfrastructureFeeRate / 100m);
            var targetMargin = cost * (profile.TargetMarginPercent / 100m);
            var extraBuffer = cost * (profile.ExtraBufferPercent / 100m);
            var gross = cost + infrastructureFee + targetMargin + extraBuffer + options.FixedCostRial;
            var withCommission = gross * (1m + profile.CommissionRate / 100m);
            var rounded = RoundToStep(withCommission, step);

            var achievedProfitPercent = cost == 0 ? 0 : ((rounded - cost) / cost) * 100m;

            var adjustedForMin = false;
            var adjustedForMax = false;

            if (achievedProfitPercent < profile.MinMarginPercent)
            {
                var minimumTarget = cost * (1m + profile.MinMarginPercent / 100m);
                var adjusted = RoundToStep(minimumTarget, step);
                _logger.Warning(
                    "Tapsi price calc: Rounded price is below MinMarginPercent. SKU={Sku}, Cost={Cost}, Rounded={Rounded}, AchievedProfit={AchievedProfitPercent}, MinMarginPercent={MinMarginPercent}, Adjusted={Adjusted}",
                    input.Sku,
                    cost,
                    rounded,
                    achievedProfitPercent,
                    profile.MinMarginPercent,
                    adjusted);

                if (adjusted > rounded)
                {
                    rounded = adjusted;
                    achievedProfitPercent = cost == 0 ? 0 : ((rounded - cost) / cost) * 100m;
                    adjustedForMin = true;
                }
            }

            if (achievedProfitPercent > profile.MaxMarginPercent)
            {
                var maximumTarget = cost * (1m + profile.MaxMarginPercent / 100m);
                var adjusted = RoundToStep(maximumTarget, step);

                _logger.Warning(
                    "Tapsi price calc: Rounded price is above MaxMarginPercent. SKU={Sku}, Cost={Cost}, Rounded={Rounded}, AchievedProfit={AchievedProfitPercent}, MaxMarginPercent={MaxMarginPercent}, Adjusted={Adjusted}",
                    input.Sku,
                    cost,
                    rounded,
                    achievedProfitPercent,
                    profile.MaxMarginPercent,
                    adjusted);

                if (adjusted < rounded)
                {
                    rounded = adjusted;
                    achievedProfitPercent = cost == 0 ? 0 : ((rounded - cost) / cost) * 100m;
                    adjustedForMax = true;
                }
            }

            if (adjustedForMin || adjustedForMax)
            {
                _logger.Information(
                    "Tapsi price calc: Margin adjustment applied. SKU={Sku}, CategoryKey={CategoryKey}, AchievedProfitPercent={AchievedProfitPercent}",
                    input.Sku,
                    input.CategoryKey,
                    achievedProfitPercent);
            }

            _logger.Information(
                "Calculated Tapsi price {FinalPrice} from cost {Cost} with CategoryKey={CategoryKey}, CommissionRate={CommissionRate}, InfrastructureFeeRate={InfrastructureFeeRate}, TargetMarginPercent={TargetMarginPercent}, FixedCostRial={FixedCostRial}, RoundingStepRial={RoundingStepRial}, AchievedProfitPercent={AchievedProfitPercent}",
                rounded,
                cost,
                input.CategoryKey,
                profile.CommissionRate,
                profile.InfrastructureFeeRate,
                profile.TargetMarginPercent,
                options.FixedCostRial,
                options.RoundingStepRial,
                achievedProfitPercent);

            return new TapsiPricingResult
            {
                Hsin = input.Hsin,
                Sku = input.Sku,
                SupplierPriceRial = cost,
                Stock = input.Stock,
                DesiredProfitPercent = input.DesiredProfitPercent,
                ShippingCost = input.ShippingCost,
                AchievedProfitPercent = achievedProfitPercent,
                FinalPriceRial = rounded,
                SpecialPriceRial = rounded
            };
        }

        private static decimal RoundToStep(decimal value, decimal step)
        {
            if (step <= 0)
            {
                return Math.Round(value, MidpointRounding.AwayFromZero);
            }

            return Math.Round(value / step, MidpointRounding.AwayFromZero) * step;
        }
    }
}
