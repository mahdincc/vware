using System;

namespace TapsiShop.ItemCreator.Models
{
    public sealed class PreCreationFailure
    {
        public string SourceId { get; init; } = string.Empty;

        public string Reason { get; init; } = string.Empty;

        public string? Context { get; init; }

        public static PreCreationFailure Create(string sourceId, string reason, string? context = null)
        {
            if (string.IsNullOrWhiteSpace(sourceId))
            {
                sourceId = "(unknown)";
            }

            return new PreCreationFailure
            {
                SourceId = sourceId,
                Reason = reason ?? string.Empty,
                Context = context
            };
        }
    }
}
