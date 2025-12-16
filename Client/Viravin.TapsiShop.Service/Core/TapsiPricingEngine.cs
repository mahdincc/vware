using System;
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

            // Fixed: single correct assignment only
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

            // NEW PATH: net-of-fees formula when flag enabled
            if (options.UseNetOfFeesFormula)
            {
                var marginPct = profile.TargetMarginPercent;
                var fixedCost = options.FixedCostRial;
                var infraPct = profile.InfrastructureFeeRate;
                var commissionPct = profile.CommissionRate;

                var feeRate = (infraPct + commissionPct) / 100m;

                _logger.Information(
                    "Tapsi price calc (NetOfFees) start: SKU={Sku}, Cost={Cost}, MarginPct={MarginPct}, Fixed={FixedCost}, InfraPct={InfraPct}, CommissionPct={CommissionPct}, FeeRate={FeeRate}",
                    input.Sku, cost, marginPct, fixedCost, infraPct, commissionPct, feeRate);

                if (feeRate >= 1m)
                {
                    _logger.Error("Tapsi price calc (NetOfFees): invalid fee configuration causing feeRate >= 1. SKU={Sku}, FeeRate={FeeRate}", input.Sku, feeRate);
                    return null;
                }

                var baseNet = cost * (1m + marginPct / 100m) + fixedCost;
                var rawSpecial = baseNet / (1m - feeRate);
                var roundedSpecial = RoundToStep(rawSpecial, step);

                var netReceived = roundedSpecial * (1m - feeRate);
                var achievedMarginPct = cost == 0 ? 0m : ((netReceived - fixedCost) - cost) / cost * 100m;

                _logger.Information(
                    "Tapsi price calc (NetOfFees) computed: rawSpecial={RawSpecial}, roundedSpecial={RoundedSpecial}, netReceived={NetReceived}, achievedMarginPct={AchievedMarginPct}",
                    rawSpecial, roundedSpecial, netReceived, achievedMarginPct);

                var adjustedForMinNet = false;
                var adjustedForMaxNet = false;

                if (achievedMarginPct < profile.MinMarginPercent)
                {
                    var desiredNetReceived = cost * (1m + profile.MinMarginPercent / 100m) + fixedCost;
                    var requiredSpecial = desiredNetReceived / (1m - feeRate);
                    var adjusted = RoundToStep(requiredSpecial, step);

                    _logger.Warning(
                        "Tapsi price calc (NetOfFees): below MinMarginPercent. SKU={Sku}, Achieved={AchievedMarginPct}, Min={MinMarginPercent}, RequiredSpecial={RequiredSpecial}, Adjusted={Adjusted}",
                        input.Sku, achievedMarginPct, profile.MinMarginPercent, requiredSpecial, adjusted);

                    if (adjusted > roundedSpecial)
                    {
                        roundedSpecial = adjusted;
                        netReceived = roundedSpecial * (1m - feeRate);
                        achievedMarginPct = cost == 0 ? 0m : ((netReceived - fixedCost) - cost) / cost * 100m;
                        adjustedForMinNet = true;
                    }
                }

                if (achievedMarginPct > profile.MaxMarginPercent)
                {
                    var desiredNetReceived = cost * (1m + profile.MaxMarginPercent / 100m) + fixedCost;
                    var requiredSpecial = desiredNetReceived / (1m - feeRate);
                    var adjusted = RoundToStep(requiredSpecial, step);

                    _logger.Warning(
                        "Tapsi price calc (NetOfFees): above MaxMarginPercent. SKU={Sku}, Achieved={AchievedMarginPct}, Max={MaxMarginPercent}, RequiredSpecial={RequiredSpecial}, Adjusted={Adjusted}",
                        input.Sku, achievedMarginPct, profile.MaxMarginPercent, requiredSpecial, adjusted);

                    if (adjusted < roundedSpecial)
                    {
                        roundedSpecial = adjusted;
                        netReceived = roundedSpecial * (1m - feeRate);
                        achievedMarginPct = cost == 0 ? 0m : ((netReceived - fixedCost) - cost) / cost * 100m;
                        adjustedForMaxNet = true;
                    }
                }

                if (adjustedForMinNet || adjustedForMaxNet)
                {
                    _logger.Information(
                        "Tapsi price calc (NetOfFees): Margin adjustment applied. SKU={Sku}, AchievedProfitPercent={AchievedProfitPercent}",
                        input.Sku, achievedMarginPct);
                }

                _logger.Information(
                    "Calculated Tapsi price (NetOfFees) {FinalPrice} from cost {Cost} with CategoryKey={CategoryKey}, FeeRate={FeeRate}, AchievedProfitPercent={AchievedProfitPercent}, RoundingStepRial={RoundingStepRial}",
                    roundedSpecial, cost, input.CategoryKey, feeRate, achievedMarginPct, options.RoundingStepRial);

                return new TapsiPricingResult
                {
                    Hsin = input.Hsin,
                    Sku = input.Sku,
                    SupplierPriceRial = cost,
                    Stock = input.Stock,
                    DesiredProfitPercent = input.DesiredProfitPercent,
                    ShippingCost = input.ShippingCost,
                    AchievedProfitPercent = achievedMarginPct,
                    FinalPriceRial = roundedSpecial,
                    SpecialPriceRial = roundedSpecial
                };
            }

            // LEGACY path (unchanged)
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
