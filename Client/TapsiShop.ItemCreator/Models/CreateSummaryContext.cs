using System.Collections.Generic;

namespace TapsiShop.ItemCreator.Models
{
    public sealed class CreateSummaryContext
    {
        public int? TotalInputCount { get; init; }

        public IReadOnlyList<PreCreationFailure> PreparationFailures { get; init; } = new List<PreCreationFailure>();
    }
}
