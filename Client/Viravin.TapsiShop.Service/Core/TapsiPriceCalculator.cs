using System;
using Microsoft.Extensions.Options;
using Serilog;
using Viravin.TapsiShop.Service.Options;
using ILogger = Serilog.ILogger;

namespace Viravin.TapsiShop.Service.Core
{
    public record struct TapsiPriceResult(decimal PriceRial, decimal SpecialPriceRial, decimal AchievedProfitPercent);

    public interface ITapsiPriceCalculator
    {
        TapsiPriceResult? Calculate(decimal supplierPriceRial, string sku);
    }

    public class TapsiPriceCalculator : ITapsiPriceCalculator
    {
        private readonly IOptions<TapsiPricingOptions> _options;
        private readonly ILogger _logger = Log.ForContext<TapsiPriceCalculator>();

        public TapsiPriceCalculator(IOptions<TapsiPricingOptions> options)
        {
            _options = options ?? throw new ArgumentNullException(nameof(options));
        }

        public TapsiPriceResult? Calculate(decimal supplierPriceRial, string sku)
        {
            var options = _options.Value;

            if (!options.Enabled)
            {
                _logger.Warning("Tapsi price calculation skipped because pricing is disabled. SKU={Sku}", sku);
                return null;
            }

            if (supplierPriceRial <= 0)
            {
                _logger.Warning("Tapsi price calculation skipped because supplier price is not positive. SKU={Sku}, SupplierPrice={SupplierPrice}", sku, supplierPriceRial);
                return null;
            }

            var cost = supplierPriceRial;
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
                    sku,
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

            return new TapsiPriceResult(rounded, rounded, achievedProfitPercent);
        }
    }
}
