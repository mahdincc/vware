using System.IO;
using System.Net;
using System.Text;
using Domains.Enums;
using Domains.ViewModels.TapsiShop;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Viravin.TapsiShop.Service.Core;
using Viravin.TapsiShop.Service.Options;
using Viravin.TapsiShop.Service.Services;
using Xunit;

namespace Viravin.TapsiShop.Service.Tests
{
    public class TapsiShopApiClientIntegrationTests
    {
        [Fact]
        public async Task UpdateProductsAsync_RefreshesToken_And_Retries_Unauthorized()
        {
            var updateCalls = 0;
            var refreshCalls = 0;
            string? firstAuth = null;
            string? secondAuth = null;
            string? updateBody = null;
            string? refreshBody = null;

            var builder = new WebHostBuilder()
                .ConfigureServices(services => services.AddRouting())
                .Configure(app =>
                {
                    app.UseRouting();
                    app.UseEndpoints(endpoints =>
                    {
                        endpoints.MapPost("/Web/Hub/vendors/v1/refresh-token", async context =>
                        {
                            refreshCalls++;
                            refreshBody = await ReadBodyAsync(context.Request.Body);

                            context.Response.StatusCode = (int)HttpStatusCode.OK;
                            context.Response.ContentType = "application/json";
                            await context.Response.WriteAsync(
                                "{\"success\":true,\"data\":{\"token\":\"new-token\",\"expireDate\":\"2030-01-01T00:00:00Z\"}}");
                        });

                        endpoints.MapPut("/web/hub/vendors/v1/products", async context =>
                        {
                            updateCalls++;
                            var auth = context.Request.Headers["TapsiShop.Hub.Authorization"].ToString();
                            if (updateCalls == 1)
                            {
                                firstAuth = auth;
                                context.Response.StatusCode = (int)HttpStatusCode.Unauthorized;
                                await context.Response.WriteAsync("{\"success\":false}");
                                return;
                            }

                            secondAuth = auth;
                            updateBody = await ReadBodyAsync(context.Request.Body);
                            context.Response.StatusCode = (int)HttpStatusCode.OK;
                            context.Response.ContentType = "application/json";
                            await context.Response.WriteAsync(
                                "{\"success\":true,\"data\":{\"status\":true,\"data\":[{\"id\":\"SKU001\",\"status\":true,\"messages\":[],\"currentOriginalPrice\":1000,\"currentFinalPrice\":900,\"currentOnHandQuantity\":1,\"referenceCode\":\"ref-1\"}]}}");
                        });
                    });
                });

            using var server = new TestServer(builder);
            using var httpClient = server.CreateClient();
            httpClient.BaseAddress = new Uri("https://vendorgw.tapsi.shop");

            var settings = Options.Create(new SettingsViewModel
            {
                RepetitionPerDay = "1H",
                GoogleSpreadSheetID = "sheet",
                SheetName = "sheet",
                SheetColumnRange = "!A:Z",
                TapsiShopAuthorization = "old-token",
                TapsiShopStock = 1,
                StartIndexOnGoogleSheet = 1,
                SnappshopLinkColumn = 1,
                StatusColumn = 1,
                SnappshopColorColumn = 1,
                TapsiShopHsinColumn = 1,
                TapsiShopSpecialPriceRate = "0",
                TapsiShopSkuColumn = 1,
                CustomProductCount = 0,
                TapsiShopGetMethodPageCount = 10,
                TaskDelay = 0,
                ShowChrome = false,
                PriceBalanceType = PriceBalanceType.Sum,
                PriceBalancePercentage = 0,
                BatchSizeForRunTasks = 1,
                ViravinNameInSnappShop = "test"
            });

            var pricingOptions = Options.Create(new TapsiPricingOptions
            {
                TokenName = "VWare"
            });
            var apiOptions = Options.Create(new TapsiApiOptions
            {
                MaxRetries = 0
            });
            var shopOptions = Options.Create(new TapsiShopOptions
            {
                BaseUrl = "https://vendorgw.tapsi.shop"
            });

            var tokenStore = new StaticTokenStore(new TapsiTokenSnapshot
            {
                Token = "old-token",
                ExpiresAt = DateTimeOffset.UtcNow.AddDays(7)
            });

            var tokenManager = new TapsiTokenManager(settings, pricingOptions, new SingleClientFactory(httpClient), tokenStore);
            var apiClient = new TapsiShopApiClient(httpClient, shopOptions, apiOptions, NullLogger<TapsiShopApiClient>.Instance, tokenManager);

            var payload = new TapsiProductViewModel
            {
                products = new List<product>
                {
                    new product
                    {
                        id = "SKU001",
                        stock = 1,
                        price = 1000,
                        specialprice = 900,
                        referenceCode = "ref-1"
                    }
                }
            };

            var response = await apiClient.UpdateProductsAsync(payload);

            Assert.True(response.IsSuccessStatusCode);
            Assert.Equal(2, updateCalls);
            Assert.Equal(1, refreshCalls);
            Assert.Equal("old-token", firstAuth);
            Assert.Equal("new-token", secondAuth);
            Assert.NotNull(updateBody);
            Assert.Contains("\"specialprice\":900", updateBody);
            Assert.Contains("\"referenceCode\":\"ref-1\"", updateBody);
            Assert.NotNull(refreshBody);
            Assert.Contains("\"token\":\"old-token\"", refreshBody);
            Assert.Contains("\"name\":\"VWare\"", refreshBody);
            Assert.Contains("\"expiredAt\":", refreshBody);
            Assert.Equal(1, tokenStore.SaveCallCount);
            Assert.Equal("new-token", tokenStore.SavedSnapshot?.Token);
        }

        private static async Task<string> ReadBodyAsync(Stream body)
        {
            using var reader = new StreamReader(body, Encoding.UTF8);
            return await reader.ReadToEndAsync();
        }

        private sealed class SingleClientFactory : IHttpClientFactory
        {
            private readonly HttpClient _client;

            public SingleClientFactory(HttpClient client)
            {
                _client = client;
            }

            public HttpClient CreateClient(string name) => _client;
        }

        private sealed class StaticTokenStore : ITapsiTokenStore
        {
            private readonly TapsiTokenSnapshot _snapshot;

            public StaticTokenStore(TapsiTokenSnapshot snapshot)
            {
                _snapshot = snapshot;
            }

            public int SaveCallCount { get; private set; }
            public TapsiTokenSnapshot? SavedSnapshot { get; private set; }

            public bool TryLoad(out TapsiTokenSnapshot snapshot)
            {
                snapshot = _snapshot;
                return true;
            }

            public void Save(TapsiTokenSnapshot snapshot)
            {
                SaveCallCount++;
                SavedSnapshot = snapshot;
            }
        }
    }
}
