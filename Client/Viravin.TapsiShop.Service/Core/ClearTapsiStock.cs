using Domains.ViewModels.TapsiShop;
using Microsoft.Extensions.Options;
using Serilog;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using ILogger = Serilog.ILogger;

namespace Viravin.TapsiShop.Service.Core
{
    public class ClearTapsiStock
    {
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
                var request = new HttpRequestMessage(HttpMethod.Put, "https://vendorgw.dartil.com/web/hub/vendors/v1/products");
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
                //Console.WriteLine(await response.Content.ReadAsStringAsync());

                return true;
            }
            catch (Exception ex)
            {
                _logger.Error(ex, "ClearTapsiStock: UpdateProductAsync failed.");

                return false;
            }
        }

        public async Task SetCustomProductCountAsync()
        {
            try
            {
                _logger.Information("ClearTapsiStock: SetCustomProductCountAsync started.");
                int index = 1;
                while (true)
                {
                    var pageNumber = index;
                    _logger.Information("ClearTapsiStock: Fetching product page {PageNumber} from Tapsi.", pageNumber);
                    var client = new HttpClient();
                    var request = new HttpRequestMessage(HttpMethod.Get, $"https://vendorgw.dartil.com/web/hub/vendors/v1/products/{index}/{_settings.TapsiShopGetMethodPageCount}");
                    request.Headers.Add("accept", "text/plain");
                    request.Headers.Add("client-name", "Swagger on HIT.Hastim.Hub.Endpoints.WebApi");
                    request.Headers.Add("client-version", "1.0.0.0");
                    request.Headers.Add("TapsiShop.Hub.Authorization", _settings.TapsiShopAuthorization);
                    //var content = new StringContent(string.Empty);
                    //content.Headers.ContentType = new MediaTypeHeaderValue("application/json");
                    var content = new StringContent(string.Empty, null, "application/json");
                    request.Content = content;
                    var response = await client.SendAsync(request);
                    //response.EnsureSuccessStatusCode();
                    if (response.StatusCode == System.Net.HttpStatusCode.BadRequest)
                    {
                        break;
                    }
                    index++;

                    var responseBody = await response.Content.ReadAsStringAsync();
                    var options = new JsonSerializerOptions
                    {
                        PropertyNameCaseInsensitive = true
                    };
                    TapsiGetProductViewModel data = JsonSerializer.Deserialize<TapsiGetProductViewModel>(responseBody, options);
                    if (data != null && data.Data != null && data.Success)
                    {
                        //data.Data.Items.ForEach(item => item.AvailableQuantity = 2);
                        List<product> products = new List<product>();
                        foreach (var item in data.Data.Items)
                        {
                            if (Regex.IsMatch(item.Sku.Trim(), @"^[a-zA-Z0-9]+$"))
                            {
                                product product = new product();
                                product.id = item.Sku.Trim();
                                product.stock = _settings.CustomProductCount;
                                product.specialprice = long.Parse(item.FinalPrice.ToString().Replace(".00", ""));
                                product.price = long.Parse(item.OriginalPrice.ToString().Replace(".00", ""));

                                products.Add(product);
                            }
                        }

                        TapsiProductViewModel tapsiProduct = new TapsiProductViewModel();
                        tapsiProduct.products = products;
                        var updateResult = await UpdateProductAsync(tapsiProduct);
                        _logger.Information(
                            "ClearTapsiStock: PUT completed for page {PageNumber}. Success={Success}. Products={ProductCount}",
                            pageNumber,
                            updateResult,
                            products.Count);
                    }
                }
                _logger.Information("ClearTapsiStock: SetCustomProductCountAsync completed successfully.");
            }
            catch (Exception ex)
            {
                _logger.Error(ex, "ClearTapsiStock: SetCustomProductCountAsync failed.");
            }
        }
    }
}
