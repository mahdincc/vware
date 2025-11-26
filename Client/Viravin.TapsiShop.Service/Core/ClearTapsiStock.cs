using Domains.ViewModels.TapsiShop;
using Microsoft.Extensions.Options;
using Serilog;
using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using ILogger = Serilog.ILogger;

namespace Viravin.TapsiShop.Service.Core
{
    public class ClearTapsiStock
    {
        private const string ProductsEndpointTemplate = "https://vendorgw.tapsi.shop/web/hub/vendors/v1/products/{0}/{1}";
        private readonly SettingsViewModel _settings;
        private readonly ILogger _logger = Log.ForContext<ClearTapsiStock>();

        public ClearTapsiStock(IOptions<SettingsViewModel> settings)
        {
            _settings = settings.Value;
        }

        private async Task<bool> UpdateProductAsync(TapsiProductViewModel tapsiProduct)
        {
            try
            {
                _logger.Information("ClearTapsiStock: Sending stock reset for {ProductCount} products.", tapsiProduct.products?.Count ?? 0);
                var client = new HttpClient();
                var request = new HttpRequestMessage(HttpMethod.Put, "https://vendorgw.tapsi.shop/web/hub/vendors/v1/products");
                request.Headers.Add("accept", "text/plain");
                request.Headers.Add("client-name", "Swagger on HIT.Hastim.Hub.Endpoints.WebApi");
                request.Headers.Add("client-version", "1.0.0.0");
                request.Headers.Add("TapsiShop.Hub.Authorization", _settings.TapsiShopAuthorization);

                var options = new JsonSerializerOptions
                {
                    Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
                };
                var content = new StringContent(JsonSerializer.Serialize(tapsiProduct, options), null, "application/json");
                request.Content = content;
                var response = await client.SendAsync(request);
                _logger.Information("ClearTapsiStock: PUT response StatusCode={StatusCode}", response.StatusCode);
                response.EnsureSuccessStatusCode();
                return true;
            }
            catch (Exception ex)
            {
                _logger.Error(ex, "ClearTapsiStock: UpdateProductAsync failed.");
                return false;
            }
        }

        public async Task<bool> ResetAllStockAsync(int targetStock, CancellationToken cancellationToken = default)
        {
            try
            {
                targetStock = Math.Max(0, targetStock);
                var pageSize = Math.Max(1, _settings.TapsiShopGetMethodPageCount);
                _logger.Information("ClearTapsiStock: ResetAllStockAsync starting with target stock {TargetStock}.", targetStock);

                using var client = new HttpClient();
                int pageNumber = 1;

                while (!cancellationToken.IsCancellationRequested)
                {
                    _logger.Information("ClearTapsiStock: Fetching product page {PageNumber}.", pageNumber);
                    var pageData = await FetchProductPageAsync(client, pageNumber, pageSize, cancellationToken);
                    if (pageData == null || pageData.Data == null || pageData.Data.Items == null || pageData.Data.Items.Count == 0 || pageData.Success != true)
                    {
                        _logger.Information("ClearTapsiStock: No products returned for page {PageNumber}; ending pagination.", pageNumber);
                        break;
                    }

                    var resetProducts = BuildProductsForReset(pageData.Data.Items, targetStock);
                    if (resetProducts.Count > 0)
                    {
                        var tapsiProduct = new TapsiProductViewModel { products = resetProducts };
                        var updateResult = await UpdateProductAsync(tapsiProduct);
                        _logger.Information(
                            "ClearTapsiStock: PUT completed for page {PageNumber}. Success={Success}. Products={ProductCount}",
                            pageNumber,
                            updateResult,
                            resetProducts.Count);
                    }
                    else
                    {
                        _logger.Information("ClearTapsiStock: Page {PageNumber} contained no valid SKUs.", pageNumber);
                    }

                    pageNumber++;
                }

                _logger.Information("ClearTapsiStock: ResetAllStockAsync completed successfully.");
                return true;
            }
            catch (Exception ex)
            {
                _logger.Error(ex, "ClearTapsiStock: ResetAllStockAsync failed.");
                return false;
            }
        }

        public async Task SetCustomProductCountAsync()
        {
            await ResetAllStockAsync(_settings.CustomProductCount);
        }

        private static List<product> BuildProductsForReset(List<Item> items, int stock)
        {
            var products = new List<product>();
            foreach (var item in items)
            {
                if (item == null || string.IsNullOrWhiteSpace(item.Sku))
                {
                    continue;
                }

                var sku = item.Sku.Trim();
                if (!Regex.IsMatch(sku, @"^[a-zA-Z0-9]+$"))
                {
                    continue;
                }

                products.Add(new product
                {
                    id = sku,
                    stock = stock,
                    price = ConvertPrice(item.OriginalPrice),
                    specialprice = ConvertPrice(item.FinalPrice)
                });
            }

            return products;
        }

        private async Task<TapsiGetProductViewModel?> FetchProductPageAsync(HttpClient client, int pageNumber, int pageSize, CancellationToken cancellationToken)
        {
            var endpoint = string.Format(ProductsEndpointTemplate, pageNumber, pageSize);
            using var request = new HttpRequestMessage(HttpMethod.Get, endpoint);
            request.Headers.Add("accept", "text/plain");
            request.Headers.Add("client-name", "Swagger on HIT.Hastim.Hub.Endpoints.WebApi");
            request.Headers.Add("client-version", "1.0.0.0");
            request.Headers.Add("TapsiShop.Hub.Authorization", _settings.TapsiShopAuthorization);
            request.Content = new StringContent(string.Empty, null, "application/json");

            var response = await client.SendAsync(request, cancellationToken);
            if (response.StatusCode == HttpStatusCode.BadRequest)
            {
                _logger.Information("ClearTapsiStock: BadRequest received while fetching page {PageNumber}.", pageNumber);
                return null;
            }

            response.EnsureSuccessStatusCode();
            var responseBody = await response.Content.ReadAsStringAsync(cancellationToken);
            var options = new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            };
            return JsonSerializer.Deserialize<TapsiGetProductViewModel>(responseBody, options);
        }

        private static long ConvertPrice(decimal value)
        {
            return (long)Math.Round(value, MidpointRounding.AwayFromZero);
        }
    }
}
