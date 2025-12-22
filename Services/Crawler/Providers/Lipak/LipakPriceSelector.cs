using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Newtonsoft.Json.Linq;
using Serilog;

namespace Crawler.Providers.Lipak
{
    public sealed class LipakPriceSelection
    {
        public long? Price { get; init; }
        public string? FieldUsed { get; init; }
        public IReadOnlyDictionary<string, long> Candidates { get; init; } = new Dictionary<string, long>();
        public string? Warning { get; init; }
    }

    public static class LipakPriceSelector
    {
        public static LipakPriceSelection SelectPrice(JObject variant, JObject? currentVariant, bool debugLogging)
        {
            var candidates = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
            AddCandidate(candidates, "salePrice", variant?["salePrice"]);
            AddCandidate(candidates, "basePrice", variant?["basePrice"]);
            AddCandidate(candidates, "price", variant?["price"]);
            AddCandidate(candidates, "amount", variant?["amount"]);

            var orderedFields = new[] { "salePrice", "basePrice", "price", "amount" };
            foreach (var field in orderedFields)
            {
                if (candidates.TryGetValue(field, out var value) && IsSane(value, candidates.Values))
                {
                    LogCandidatesIfNeeded(debugLogging, field, value, candidates);
                    return new LipakPriceSelection
                    {
                        Price = value,
                        FieldUsed = field,
                        Candidates = candidates
                    };
                }
            }

            if (currentVariant != null)
            {
                var currentCandidates = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
                AddCandidate(currentCandidates, "currentLPV.salePrice", currentVariant["salePrice"]);
                AddCandidate(currentCandidates, "currentLPV.basePrice", currentVariant["basePrice"]);
                foreach (var field in currentCandidates.Keys.OrderBy(k => k, StringComparer.Ordinal))
                {
                    var value = currentCandidates[field];
                    if (IsSane(value, currentCandidates.Values))
                    {
                        LogCandidatesIfNeeded(debugLogging, field, value, currentCandidates);
                        return new LipakPriceSelection
                        {
                            Price = value,
                            FieldUsed = field,
                            Candidates = currentCandidates
                        };
                    }
                }
            }

            if (debugLogging && candidates.Count > 0)
            {
                Log.Debug("Lipak price selection failed. Candidates={Candidates}", candidates);
            }

            return new LipakPriceSelection
            {
                Price = null,
                Warning = "No reliable price candidate found.",
                Candidates = candidates
            };
        }

        private static void AddCandidate(IDictionary<string, long> candidates, string fieldName, JToken? token)
        {
            if (token == null)
            {
                return;
            }

            if (!TryReadPrice(token, out var value))
            {
                return;
            }

            if (value <= 0)
            {
                return;
            }

            candidates[fieldName] = value;
        }

        private static bool TryReadPrice(JToken token, out long value)
        {
            value = 0;
            if (token == null)
            {
                return false;
            }

            if (token.Type == JTokenType.Integer)
            {
                value = token.Value<long>();
                return true;
            }

            if (token.Type == JTokenType.Float)
            {
                value = (long)Math.Round(token.Value<double>());
                return true;
            }

            if (token.Type == JTokenType.String)
            {
                var str = token.Value<string>() ?? string.Empty;
                if (long.TryParse(str, NumberStyles.Any, CultureInfo.InvariantCulture, out value))
                {
                    return true;
                }

                var digits = new string(str.Where(char.IsDigit).ToArray());
                return long.TryParse(digits, NumberStyles.Any, CultureInfo.InvariantCulture, out value);
            }

            if (token is JObject obj)
            {
                return TryReadPrice(obj["amount"], out value);
            }

            return false;
        }

        private static bool IsSane(long value, IEnumerable<long> candidates)
        {
            if (value <= 0)
            {
                return false;
            }

            var max = candidates.DefaultIfEmpty(value).Max();
            if (max <= 0)
            {
                return false;
            }

            return value >= max * 0.2;
        }

        private static void LogCandidatesIfNeeded(bool debugLogging, string field, long value, IDictionary<string, long> candidates)
        {
            if (!debugLogging || candidates.Count <= 1)
            {
                return;
            }

            Log.Debug(
                "Lipak price selection. Field={Field} Price={Price} Candidates={Candidates}",
                field,
                value,
                candidates);
        }
    }
}
