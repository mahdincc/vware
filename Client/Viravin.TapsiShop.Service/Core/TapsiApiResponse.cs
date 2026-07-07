using System.Net;

namespace Viravin.TapsiShop.Service.Core
{
    public sealed class TapsiApiResponse<T>
    {
        public bool IsSuccessStatusCode { get; init; }

        public HttpStatusCode StatusCode { get; init; }

        public string? Body { get; init; }

        public T? Payload { get; init; }
    }
}
