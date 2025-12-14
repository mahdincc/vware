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

        public TapsiPricingEngine(IOptions<TapsiPricingOptions> options)
        {
            _options = options ?? throw new ArgumentNullException(nameof(options));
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

            var gross = cost * (1m + options.ProfitPercent / 100m) + options.FixedCostRial;
            var withCommission = gross * (1m + options.CommissionPercent / 100m);
            var rounded = Math.Round(withCommission / step, MidpointRounding.AwayFromZero) * step;

            var achievedProfitPercent = cost == 0 ? 0 : ((rounded - cost) / cost) * 100m;

            if (achievedProfitPercent < options.MinProfitPercent)
            {
                var minimumTarget = cost * (1m + options.MinProfitPercent / 100m);
                var adjusted = Math.Round(minimumTarget / step, MidpointRounding.AwayFromZero) * step;

                _logger.Warning(
                    "Tapsi price calc: Rounded price is below MinProfitPercent. SKU={Sku}, Cost={Cost}, Rounded={Rounded}, AchievedProfit={AchievedProfitPercent}, MinProfitPercent={MinProfitPercent}, Adjusted={Adjusted}",
                    input.Sku,
                    cost,
                    rounded,
                    achievedProfitPercent,
                    options.MinProfitPercent,
                    adjusted);

                if (adjusted > rounded)
                {
                    rounded = adjusted;
                    achievedProfitPercent = cost == 0 ? 0 : ((rounded - cost) / cost) * 100m;
                }
            }

            _logger.Information(
                "Calculated Tapsi price {FinalPrice} from cost {Cost} with ProfitPercent={ProfitPercent}, CommissionPercent={CommissionPercent}, FixedCostRial={FixedCostRial}, RoundingStepRial={RoundingStepRial}, AchievedProfitPercent={AchievedProfitPercent}",
                rounded,
                cost,
                options.ProfitPercent,
                options.CommissionPercent,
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
    }
}
