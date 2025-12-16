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

            // Unified net-of-fees solver (correct algebraic solution per business rule)
            {
                // C = Supplier cost
                var C = cost;
                // M = Target margin fraction
                var M = profile.TargetMarginPercent / 100m;
                // F = Fixed cost rial
                var F = options.FixedCostRial;
                // R = Total fee rate fraction (commission + infra)
                var R = (profile.CommissionRate + profile.InfrastructureFeeRate) / 100m;

                _logger.Information(
                    "Tapsi price calc (NetOfFees) start: SKU={Sku}, SupplierCost={Cost}, TargetMarginPct={TargetMarginPct}, FixedCost={Fixed}, CommissionPct={CommissionPct}, InfrastructurePct={InfrastructurePct}, R={FeeRate}",
                    input.Sku, C, profile.TargetMarginPercent, F, profile.CommissionRate, profile.InfrastructureFeeRate, R);

                if (R >= 1m)
                {
                    _logger.Error("Invalid fee configuration: total fee rate R >= 1. SKU={Sku}, R={R}", input.Sku, R);
                    return null;
                }

                // Solve algebraically: P_raw = (C*(1+M) + F) / (1 - R)
                var P_raw = (C * (1m + M) + F) / (1m - R);

                // Apply rounding rules: round down, test, if fails then round up to ensure margin not reduced below target
                var P_down = RoundDownToStep(P_raw, step);

                decimal selectedP = P_down;

                decimal netPayment_down = selectedP * (1m - R) - F; // NetPayment = P*(1-R) - F
                decimal netProfit_down = netPayment_down - C; // NetProfit = NetPayment - C
                decimal achievedPct_down = C == 0m ? 0m : (netProfit_down / C) * 100m;

                // If P_down does not meet target margin, try P_up (smallest that is >= P_raw)
                if (achievedPct_down < profile.TargetMarginPercent)
                {
                    var P_up = RoundUpToStep(P_raw, step);
                    decimal netPayment_up = P_up * (1m - R) - F;
                    decimal netProfit_up = netPayment_up - C;
                    decimal achievedPct_up = C == 0m ? 0m : (netProfit_up / C) * 100m;

                    if (achievedPct_up >= profile.TargetMarginPercent)
                    {
                        selectedP = P_up;
                        netPayment_down = netPayment_up;
                        netProfit_down = netProfit_up;
                        achievedPct_down = achievedPct_up;
                    }
                }

                // Final checks
                var FeeAmount = selectedP * R;
                var NetPayment = selectedP * (1m - R) - F;
                var NetProfit = NetPayment - C;
                var AchievedProfitPercent = C == 0m ? 0m : (NetProfit / C) * 100m;

                // Never allow negative net profit
                if (NetProfit < 0m)
                {
                    _logger.Warning("Tapsi price calc: computed net profit negative. SKU={Sku}, SupplierCost={Cost}, SelectedPrice={Price}, NetProfit={NetProfit}", input.Sku, C, selectedP, NetProfit);
                    return null;
                }

                // Enforce MinMarginPercent constraint: reject/skip SKU if below minimum
                if (AchievedProfitPercent < profile.MinMarginPercent)
                {
                    _logger.Warning("Tapsi price calc: achieved profit below MinMarginPercent. SKU={Sku}, Achieved={Achieved}, Min={Min}", input.Sku, AchievedProfitPercent, profile.MinMarginPercent);
                    return null;
                }

                // Log audit info per SKU
                _logger.Information(
                    "Tapsi pricing audit: SKU={Sku}, SupplierCostRial={SupplierCostRial}, FinalCustomerPrice={FinalCustomerPrice}, FeeAmount={FeeAmount}, FixedCostRial={FixedCostRial}, NetPayment={NetPayment}, NetProfit={NetProfit}, AchievedProfitPercent={AchievedProfitPercent}",
                    input.Sku,
                    C,
                    selectedP,
                    FeeAmount,
                    F,
                    NetPayment,
                    NetProfit,
                    AchievedProfitPercent);

                if (AchievedProfitPercent > profile.MaxMarginPercent)
                {
                    _logger.Warning("Tapsi price calc: achieved profit above MaxMarginPercent. SKU={Sku}, Achieved={Achieved}, Max={Max}", input.Sku, AchievedProfitPercent, profile.MaxMarginPercent);
                    // Do not silently clamp; business rules required explicit action to cap.
                }

                // Return result with price fields equal (price == specialPrice per requirement)
                return new TapsiPricingResult
                {
                    Hsin = input.Hsin,
                    Sku = input.Sku,
                    SupplierPriceRial = C,
                    Stock = input.Stock,
                    DesiredProfitPercent = input.DesiredProfitPercent,
                    ShippingCost = input.ShippingCost,
                    AchievedProfitPercent = AchievedProfitPercent,
                    FinalPriceRial = selectedP,
                    SpecialPriceRial = selectedP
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

        private static decimal RoundDownToStep(decimal value, decimal step)
        {
            if (step <= 0)
            {
                return Math.Floor(value);
            }

            return Math.Floor(value / step) * step;
        }

        private static decimal RoundUpToStep(decimal value, decimal step)
        {
            if (step <= 0)
            {
                return Math.Ceiling(value);
            }

            return Math.Ceiling(value / step) * step;
        }
    }
}
