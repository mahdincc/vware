using Domains.ViewModels.TapsiShop;

namespace Viravin.TapsiShop.Service.Core
{
    public sealed class TapsiUpdateResponse
    {
        public bool Success { get; init; }

        public bool? DataStatus { get; init; }

        public IReadOnlyList<TapsiUpdateItemResult> Items { get; init; } = Array.Empty<TapsiUpdateItemResult>();
    }

    public sealed class TapsiUpdateItemResult
    {
        public string? Id { get; init; }
        public string? Sku { get; init; }
        public bool Status { get; init; }
        public IReadOnlyList<string> Messages { get; init; } = Array.Empty<string>();
        public decimal? CurrentOriginalPrice { get; init; }
        public decimal? CurrentFinalPrice { get; init; }
        public int? CurrentOnHandQuantity { get; init; }
        public string? ReferenceCode { get; init; }
    }

    public static class TapsiUpdateResponseParser
    {
        public static TapsiUpdateResponse Parse(TapsiResultViewModel? model)
        {
            var items = new List<TapsiUpdateItemResult>();

            if (model?.Data?.Data != null)
            {
                foreach (var item in model.Data.Data)
                {
                    items.Add(new TapsiUpdateItemResult
                    {
                        Id = item.Id,
                        Sku = item.Sku,
                        Status = item.Status,
                        Messages = NormalizeMessages(item.Messages),
                        CurrentOriginalPrice = item.CurrentOriginalPrice,
                        CurrentFinalPrice = item.CurrentFinalPrice,
                        CurrentOnHandQuantity = item.CurrentOnHandQuantity,
                        ReferenceCode = item.ReferenceCode
                    });
                }
            }

            return new TapsiUpdateResponse
            {
                Success = model?.Success ?? false,
                DataStatus = model?.Data?.Status,
                Items = items
            };
        }

        private static IReadOnlyList<string> NormalizeMessages(List<object>? messages)
        {
            if (messages == null || messages.Count == 0)
            {
                return Array.Empty<string>();
            }

            var list = new List<string>(messages.Count);
            foreach (var msg in messages)
            {
                var value = msg?.ToString();
                if (!string.IsNullOrWhiteSpace(value))
                {
                    list.Add(value.Trim());
                }
            }

            return list;
        }
    }
}
