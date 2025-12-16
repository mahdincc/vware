using Microsoft.Extensions.DependencyInjection;

using Microsoft.Extensions.DependencyInjection;
using Viravin.TapsiShop.Service.Services;

namespace Viravin.TapsiShop.Service.Core
{
    public static class TapsiCatalogReaderFactory
    {
        public static void AddTapsiCatalogReader(this IServiceCollection services)
        {
            services.AddHttpClient<Services.Interfaces.ITapsiShopApiClient, Services.TapsiShopApiClient>();
            services.AddSingleton<ITapsiCatalogReader, TapsiCatalogReader>();
        }
    }
}
