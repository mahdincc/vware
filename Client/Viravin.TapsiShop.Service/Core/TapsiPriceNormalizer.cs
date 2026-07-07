using Serilog;
using ILogger = Serilog.ILogger;

namespace Viravin.TapsiShop.Service.Core
{
    /// <summary>
    /// Centralizes price normalization for TapsiShop API.
    /// Ensures all prices are in RIAL and are multiples of 10.
    /// </summary>
    public static class TapsiPriceNormalizer
    {
        private static readonly ILogger _logger = Log.ForContext(typeof(TapsiPriceNormalizer));

        /// <summary>
        /// The minimum valid multiple for TapsiShop prices.
        /// TapsiShop API requires prices to be multiples of 10 Rial.
        /// </summary>
        public const long MinimumMultiple = 10;

        /// <summary>
        /// Converts a price from source currency to Rial and rounds to nearest valid multiple.
        /// </summary>
        /// <param name="priceInSourceCurrency">Price in source currency (e.g., Toman)</param>
        /// <param name="multiplier">Conversion factor (e.g., 10 for Toman->Rial)</param>
        /// <param name="roundingStep">Rounding step (must be multiple of 10, default 10)</param>
        /// <returns>Price in Rial, rounded to nearest step</returns>
        public static long NormalizeToRial(decimal priceInSourceCurrency, decimal multiplier = 10m, decimal roundingStep = 10m)
        {
            if (priceInSourceCurrency <= 0)
            {
                return 0;
            }

            if (multiplier <= 0)
            {
                _logger.Warning("TapsiPriceNormalizer: Invalid multiplier {Multiplier}, defaulting to 10", multiplier);
                multiplier = 10m;
            }

            // Ensure rounding step is at least 10 (API requirement)
            if (roundingStep < MinimumMultiple)
            {
                _logger.Warning("TapsiPriceNormalizer: Rounding step {Step} is less than {Min}, using {Min}",
                    roundingStep, MinimumMultiple, MinimumMultiple);
                roundingStep = MinimumMultiple;
            }

            // Convert to Rial
            var priceRial = priceInSourceCurrency * multiplier;

            // Round to nearest step
            var rounded = Math.Round(priceRial / roundingStep, MidpointRounding.AwayFromZero) * roundingStep;

            // Ensure result is a valid long and multiple of 10
            var result = (long)rounded;

            // Final validation: must be multiple of 10
            if (result % MinimumMultiple != 0)
            {
                _logger.Warning("TapsiPriceNormalizer: Price {Price} is not a multiple of {Min}, adjusting",
                    result, MinimumMultiple);
                result = (result / MinimumMultiple) * MinimumMultiple;
            }

            return result;
        }

        /// <summary>
        /// Validates that a price is a valid Rial amount for TapsiShop.
        /// </summary>
        /// <param name="priceRial">Price in Rial</param>
        /// <returns>True if valid (positive and multiple of 10)</returns>
        public static bool IsValidRialPrice(long priceRial)
        {
            return priceRial > 0 && priceRial % MinimumMultiple == 0;
        }

        /// <summary>
        /// Validates that a price is a valid Rial amount, throwing if invalid.
        /// </summary>
        /// <param name="priceRial">Price in Rial</param>
        /// <param name="sku">SKU for error reporting</param>
        /// <exception cref="ArgumentException">Thrown if price is invalid</exception>
        public static void AssertValidRialPrice(long priceRial, string? sku = null)
        {
            if (priceRial <= 0)
            {
                throw new ArgumentException(
                    $"Price must be positive. Got: {priceRial}. SKU: {sku ?? "unknown"}",
                    nameof(priceRial));
            }

            if (priceRial % MinimumMultiple != 0)
            {
                throw new ArgumentException(
                    $"Price must be a multiple of {MinimumMultiple}. Got: {priceRial}. SKU: {sku ?? "unknown"}",
                    nameof(priceRial));
            }
        }

        /// <summary>
        /// Converts a decimal Rial price to long, ensuring it's a valid multiple.
        /// </summary>
        /// <param name="priceRial">Price in Rial as decimal</param>
        /// <param name="roundingStep">Rounding step (must be multiple of 10)</param>
        /// <returns>Price as long, rounded to nearest step</returns>
        public static long ToLongRial(decimal priceRial, decimal roundingStep = 10m)
        {
            if (priceRial <= 0)
            {
                return 0;
            }

            if (roundingStep < MinimumMultiple)
            {
                roundingStep = MinimumMultiple;
            }

            var rounded = Math.Round(priceRial / roundingStep, MidpointRounding.AwayFromZero) * roundingStep;
            return (long)rounded;
        }
    }
}
