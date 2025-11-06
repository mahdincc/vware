using VWare.TelegramBot.Service.Base;
using GiliX.Common;
using VWare.TelegramBot.Service.Model;
using SnappShopAdmin.Models;
using SnappShopAdmin.Enums;
using Microsoft.Extensions.Options;
using Serilog;
using Newtonsoft.Json;

namespace VWare.TelegramBot.Service.Infrastructure
{
    public class Core : BaseClass
    {
        #region Fields and Variables
        private static readonly Serilog.ILogger _logger = Log.ForContext<Core>();
        private readonly IOptionsMonitor<SettingsModel> _settingsMonitor;
        private SettingsModel _settings
        {
            get
            {
                return _settingsMonitor.CurrentValue;
            }
            set;
        }
        private readonly GoogleSheet _googleSheet;
        #endregion

        #region Constructor
        public Core(IOptionsMonitor<SettingsModel> settingsMonitor, GoogleSheet googleSheet)
        {
            _settingsMonitor = settingsMonitor;
            _googleSheet = googleSheet;
        }
        #endregion

        public async Task<Result<int>> DisableAllAsync(string token, string shopCode)
        {
            var result = new FluentResults.Result<int>();

            try
            {
                List<ProductList_Data> productListData = new List<ProductList_Data>();
                List<string> productLinkList = new List<string>();
                Dictionary<string, string> categories = new()
                {
                    { "Mobile", "AqZkDJ" },
                    { "WearableGadget", "5Db1Lq" },
                    { "Headset", "JqlK0Z" },
                    { "Tablet", "rg3QqA" },
                    { "SmartWristband", "3gR3W0" },
                    { "HomeGamingConsoles", "ngywqR" }
                };
                foreach (var categoryId in categories.Values)
                {
                    var pList = await ProductListAsync(token, shopCode, 1, categoryId: categoryId);
                    if (pList.IsSuccess && pList.Value.Data != null)
                    {
                        //productListData = pList.Value.Data;
                        productListData = productListData.Concat(pList.Value.Data!).ToList();
                        if (pList.Value.Meta.Pagination.TotalPages > 1)
                        {
                            for (int i = 2; i <= pList.Value.Meta.Pagination.TotalPages; i++)
                            {
                                pList = await ProductListAsync(token, shopCode, i, categoryId: categoryId);
                                if (pList.IsSuccess)
                                {
                                    productListData = productListData.Concat(pList.Value.Data!).ToList();
                                }
                                else
                                {
                                    result.WithErrors(pList.Errors);
                                }
                            }
                        }
                    }
                    else
                    {
                        string msg = "ProductList not found!!!";
                        foreach (var err in pList.Errors)
                        {
                            msg += ", " + err;
                        }
                        _logger.Error($"{GetThis()}: {msg}");
                        result.WithError(msg);
                    }
                }

                if (result.IsSuccess)
                {
                    productLinkList = productListData
                        .Where(p => p.Active)
                        .Select(p => p.Id)
                        .Distinct()
                        .ToList();

                    foreach (var productId in productLinkList)
                    {
                        var rtn = await ProductChangeStatusAsync(token, Status.InActive, shopCode, productId);

                        if (rtn.IsSuccess)
                        {
                            result.WithValue(value: productLinkList.Count);
                            result.WithSuccess("Done!");
                        }
                        else
                        {
                            result.WithErrors(rtn.Errors);
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                var msg = GetAllErrorMessages(ex);
                _logger.Error($"{GetThis()}: {msg}");
                result.WithError(errorMessage: msg);
            }

            return result.ConvertToDtxResult();
        }

        public async Task<Result<bool>> PreLoginAsync(string phoneNumber)
        {
            var result = new FluentResults.Result<bool>();

            if (_settings == null)
            {
                _logger.Error($"{GetThis()}: Settings not found!");
                result.WithError(errorMessage: $"{GetThis()}: Settings not found!");
                return result.ConvertToDtxResult();
            }

            string apiUrl = $"{_settings.BaseApiUrl}/api/login/pre-login";
            using HttpClient client = new HttpClient();
            try
            {
                var request = new HttpRequestMessage(HttpMethod.Post, apiUrl);
                var content = new StringContent("{\"phoneNumber\": \"" + phoneNumber + "\"}", null, "application/json");
                request.Content = content;
                var response = await client.SendAsync(request);
                //response.EnsureSuccessStatusCode();
                var responseBody = await response.Content.ReadAsStringAsync();
                var data = JsonConvert.DeserializeObject<ApiResponse<bool>>(responseBody);
                if (data is null)
                {
                    result.WithError(errorMessage: $"{GetThis()}: Error in Deserialize Object!");
                    return result.ConvertToDtxResult();
                }
                if (data.IsSuccess)
                {
                    result.WithValue(value: data.IsSuccess);
                    result.WithSuccess("ok");
                }
                else
                {
                    result.WithErrors(data.Errors);
                }
            }
            catch (HttpRequestException ex)
            {
                var msg = ex.Message;
                if (ex.InnerException != null && !string.IsNullOrEmpty(ex.InnerException.Message))
                {
                    msg += $", Inner: {ex.InnerException.Message}";
                }
                _logger.Error($"{GetThis()}: {msg}");
                //
                result.WithError(errorMessage: msg);
            }
            catch (Exception ex)
            {
                var msg = ex.Message;
                if (ex.InnerException != null && !string.IsNullOrEmpty(ex.InnerException.Message))
                {
                    msg += $", Inner: {ex.InnerException.Message}";
                }
                _logger.Error($"{GetThis()}: {msg}");
                //
                result.WithError(errorMessage: msg);
            }
            finally
            {
                client.Dispose();
            }

            return result.ConvertToDtxResult();
        }

        public async Task<Result<OtpLoginDataModel>> OtpLoginAsync(string phoneNumber, string code)
        {
            var result = new FluentResults.Result<OtpLoginDataModel>();

            if (_settings == null)
            {
                _logger.Error($"{GetThis()}: Settings not found!");
                result.WithError(errorMessage: $"{GetThis()}: Settings not found!");
                return result.ConvertToDtxResult();
            }

            string apiUrl = $"{_settings.BaseApiUrl}/api/login/otp-login";
            using HttpClient client = new HttpClient();
            try
            {
                FromBody_OtpLogin model = new FromBody_OtpLogin
                {
                    code = code,
                    phoneNumber = phoneNumber,
                };
                string json = JsonConvert.SerializeObject(model);
                var request = new HttpRequestMessage(HttpMethod.Post, apiUrl);
                var content = new StringContent(json, null, "application/json");
                request.Content = content;
                var response = await client.SendAsync(request);
                //response.EnsureSuccessStatusCode();
                var responseBody = await response.Content.ReadAsStringAsync();
                var data = JsonConvert.DeserializeObject<ApiResponse<OtpLoginDataModel>>(responseBody);
                if (data is null)
                {
                    result.WithError(errorMessage: $"{GetThis()}: Error in Deserialize Object!");
                    return result.ConvertToDtxResult();
                }
                if (data.IsSuccess)
                {
                    result.WithValue(value: data.Value!);
                    result.WithSuccess("ok");
                }
                else
                {
                    result.WithErrors(data.Errors);
                }
            }
            catch (HttpRequestException ex)
            {
                var msg = ex.Message;
                if (ex.InnerException != null && !string.IsNullOrEmpty(ex.InnerException.Message))
                {
                    msg += $", Inner: {ex.InnerException.Message}";
                }
                _logger.Error($"{GetThis()}: {msg}");
                //
                result.WithError(errorMessage: msg);
            }
            catch (Exception ex)
            {
                var msg = ex.Message;
                if (ex.InnerException != null && !string.IsNullOrEmpty(ex.InnerException.Message))
                {
                    msg += $", Inner: {ex.InnerException.Message}";
                }
                _logger.Error($"{GetThis()}: {msg}");
                //
                result.WithError(errorMessage: msg);
            }
            finally
            {
                client.Dispose();
            }

            return result.ConvertToDtxResult();
        }

        private async Task<Result<ProductListModel>> ProductListAsync(string token, string shopCode, int page, bool? activeStatus = null, string? categoryId = null)
        {
            var result = new FluentResults.Result<ProductListModel>();

            if (_settings == null)
            {
                _logger.Error($"{GetThis()}: Settings not found!");
                result.WithError(errorMessage: $"{GetThis()}: Settings not found!");
                return result.ConvertToDtxResult();
            }

            string apiUrl = $"{_settings.BaseApiUrl}/api/product/list";
            using HttpClient client = new HttpClient();
            try
            {
                FromBody_ProductList model = new FromBody_ProductList
                {
                    activeStatus = activeStatus,
                    token = token,
                    shopCode = shopCode,
                    categoryId = categoryId,
                    page = page,
                };
                string json = JsonConvert.SerializeObject(model);
                var request = new HttpRequestMessage(HttpMethod.Post, apiUrl);
                var content = new StringContent(json, null, "application/json");
                request.Content = content;
                var response = await client.SendAsync(request);
                //response.EnsureSuccessStatusCode();
                var responseBody = await response.Content.ReadAsStringAsync();
                var data = JsonConvert.DeserializeObject<ApiResponse<ProductListModel>>(responseBody);
                if (data is null)
                {
                    result.WithError(errorMessage: $"{GetThis()}: Error in Deserialize Object!");
                    return result.ConvertToDtxResult();
                }
                if (data.IsSuccess)
                {
                    result.WithValue(value: data.Value!);
                    result.WithSuccess("ok");
                }
                else
                {
                    result.WithErrors(data.Errors);
                }
            }
            catch (HttpRequestException ex)
            {
                var msg = ex.Message;
                if (ex.InnerException != null && !string.IsNullOrEmpty(ex.InnerException.Message))
                {
                    msg += $", Inner: {ex.InnerException.Message}";
                }
                _logger.Error($"{GetThis()}: {msg}");
                //
                result.WithError(errorMessage: msg);
            }
            catch (Exception ex)
            {
                var msg = ex.Message;
                if (ex.InnerException != null && !string.IsNullOrEmpty(ex.InnerException.Message))
                {
                    msg += $", Inner: {ex.InnerException.Message}";
                }
                _logger.Error($"{GetThis()}: {msg}");
                //
                result.WithError(errorMessage: msg);
            }
            finally
            {
                client.Dispose();
            }

            return result.ConvertToDtxResult();
        }

        private async Task<Result<bool>> ProductChangeStatusAsync(string token, Status status, string shopCode, string productId)
        {
            var result = new FluentResults.Result<bool>();
            if (_settings == null)
            {
                _logger.Error($"{GetThis()}: Settings not found!");
                result.WithError(errorMessage: $"{GetThis()}: Settings not found!");
                return result.ConvertToDtxResult();
            }

            string apiUrl = $"{_settings.BaseApiUrl}/api/product/change-status";
            using HttpClient client = new HttpClient();
            try
            {
                FromBody_ProductChangeStatus model = new FromBody_ProductChangeStatus
                {
                    token = token,
                    status = status,
                    shopCode = shopCode,
                    productId = productId
                };
                string json = JsonConvert.SerializeObject(model);
                var request = new HttpRequestMessage(HttpMethod.Post, apiUrl);
                var content = new StringContent(json, null, "application/json");
                request.Content = content;
                var response = await client.SendAsync(request);
                //response.EnsureSuccessStatusCode();
                var responseBody = await response.Content.ReadAsStringAsync();
                var data = JsonConvert.DeserializeObject<ApiResponse<bool>>(responseBody);
                if (data is null)
                {
                    result.WithError(errorMessage: $"{GetThis()}: Error in Deserialize Object!");
                    return result.ConvertToDtxResult();
                }
                if (data.IsSuccess)
                {
                    result.WithValue(value: data.Value);
                    result.WithSuccess("ok");
                }
                else
                {
                    result.WithErrors(data.Errors);
                }
            }
            catch (HttpRequestException ex)
            {
                var msg = ex.Message;
                if (ex.InnerException != null && !string.IsNullOrEmpty(ex.InnerException.Message))
                {
                    msg += $", Inner: {ex.InnerException.Message}";
                }
                _logger.Error($"{GetThis()}: {msg}");
                //
                result.WithError(errorMessage: msg);
            }
            catch (Exception ex)
            {
                var msg = ex.Message;
                if (ex.InnerException != null && !string.IsNullOrEmpty(ex.InnerException.Message))
                {
                    msg += $", Inner: {ex.InnerException.Message}";
                }
                _logger.Error($"{GetThis()}: {msg}");
                //
                result.WithError(errorMessage: msg);
            }
            finally
            {
                client.Dispose();
            }

            return result.ConvertToDtxResult();
        }

        public async Task<Result> InsertProductAsync(string url, string token)
        {
            var result = new FluentResults.Result();
            try
            {
                Random random = new Random();
                int index = random.Next(5000, 10000);
                var productId = url.Replace("?nip", "").Trim().Split('-').Last();

                var resultInfo = await SearchInfoAsync(token, productId);
                if (resultInfo != null && resultInfo.IsSuccess)
                {
                    var productCode = resultInfo.Value.Data.First().ProductCode;

                    await Task.Delay(1000);
                    var information = await AllInfoAsync(token, productCode);

                    var WarrantyList = information.Value.Data.Warranties;
                    var warrantyId = WarrantyList.First(q => q.CompanyTitle == "شرکتی" && q.Duration.Contains("18")).Id;

                    //long price = information.Value.Data.BuyBox.Price ?? 1_000_000_000;
                    long price = information.Value.Data.BuyBox ?? 1_000_000_000;

                    if (information.Value.Data.Attributes.Variation.Items != null && information.Value.Data.Attributes.Variation.Items.Count > 0)
                    {
                        var colorList = information.Value.Data.Attributes.Variation.Items.Where(q => q.Title == "رنگ");
                        var color = colorList.First();
                        var colorId = color.Id;
                        var colorItems = color.Items;

                        foreach (var item in colorItems)
                        {
                            List<Product_Variation> variations = new List<Product_Variation>();
                            Product_Variation productVariation = new Product_Variation
                            {
                                AttributeId = colorId,
                                AttributeValue = item.Id
                            };
                            variations.Add(productVariation);

                            index = random.Next(5000, 10000);

                            var Product = new Product
                            {
                                WarrantyId = warrantyId,
                                LeadTime = 1,
                                PackagingHeight = 30,
                                PackagingLength = 30,
                                PackagingWeight = 300,
                                PackagingWidth = 30,
                                HasExpressDelivery = true,
                                Stock = 1,
                                Capacity = 1,
                                Sku = $"VWNM" + index,
                                Variations = variations,
                                Price = price,
                                ProductId = productCode,
                            };
                            //ProductService productService = new ProductService();

                            await Task.Delay(1000);
                            var pCode = await ProductInsertAsync(token, _settings.ShopCode, Product);

                            //
                            if (pCode != null && pCode.IsSuccess)
                            {
                                await Task.Delay(1000);
                                var ret = await ProductChangeStatusAsync(token, Status.InActive, _settings.ShopCode, pCode.Value.InventoryProductId);
                                Console.WriteLine($"{index} - Product ID ({ret.IsSuccess}): {pCode.Value.InventoryProductId} - {url}");
                            }
                            else if (pCode != null && pCode.IsFailed)
                            {
                                string errMsg = "";
                                foreach (var err in pCode.Errors)
                                {
                                    errMsg += err + ", ";
                                }
                                Console.WriteLine($"{index} - Product ID (False): {errMsg} - {url}");
                            }
                        }
                    }
                    else
                    {
                        var Product = new Product
                        {
                            WarrantyId = warrantyId,
                            LeadTime = 1,
                            PackagingHeight = 30,
                            PackagingLength = 30,
                            PackagingWeight = 300,
                            PackagingWidth = 30,
                            HasExpressDelivery = true,
                            Stock = 1,
                            Capacity = 1,
                            Sku = $"VWNM" + index,
                            Variations = [],
                            Price = price,
                            ProductId = productCode,
                        };
                        //ProductService productService = new ProductService();

                        await Task.Delay(1000);
                        var pCode = await ProductInsertAsync(token, _settings.ShopCode, Product);

                        //
                        if (pCode != null && pCode.IsSuccess)
                        {
                            await Task.Delay(1000);
                            var ret = await ProductChangeStatusAsync(token, Status.InActive, _settings.ShopCode, pCode.Value.InventoryProductId);
                            Console.WriteLine($"{index} - Product ID ({ret.IsSuccess}): {pCode.Value.InventoryProductId} - {url}");
                        }
                        else if (pCode != null && pCode.IsFailed)
                        {
                            string errMsg = "";
                            foreach (var err in pCode.Errors)
                            {
                                errMsg += err + ", ";
                            }
                            Console.WriteLine($"{index} - Product ID (False): {errMsg} - {url}");
                        }
                    }
                    result.WithSuccess("ok");
                }
                else
                {
                    result.WithError(errorMessage: "The link is not valid!");
                }
            }
            catch (Exception ex)
            {
                var msg = ex.Message;
                if (ex.InnerException != null && !string.IsNullOrEmpty(ex.InnerException.Message))
                {
                    msg += $", Inner: {ex.InnerException.Message}";
                }
                _logger.Error($"{GetThis()}: {msg}");
                //
                result.WithError(errorMessage: msg);
            }

            return result.ConvertToDtxResult();
        }

        private async Task<Result<SearchInformationModel>> SearchInfoAsync(string token, string productId)
        {
            var result = new FluentResults.Result<SearchInformationModel>();

            if (_settings == null)
            {
                _logger.Error($"{GetThis()}: Settings not found!");
                result.WithError(errorMessage: $"{GetThis()}: Settings not found!");
                return result.ConvertToDtxResult();
            }

            string apiUrl = $"{_settings.BaseApiUrl}/api/information/search-info";
            using HttpClient client = new HttpClient();
            try
            {
                FromBody_SearchInfo model = new FromBody_SearchInfo
                {
                    productId = productId,
                    token = token,
                };
                string json = JsonConvert.SerializeObject(model);
                var request = new HttpRequestMessage(HttpMethod.Post, apiUrl);
                var content = new StringContent(json, null, "application/json");
                request.Content = content;
                var response = await client.SendAsync(request);
                //response.EnsureSuccessStatusCode();
                var responseBody = await response.Content.ReadAsStringAsync();
                var data = JsonConvert.DeserializeObject<ApiResponse<SearchInformationModel>>(responseBody);
                if (data is null)
                {
                    result.WithError(errorMessage: $"{GetThis()}: Error in Deserialize Object!");
                    return result.ConvertToDtxResult();
                }
                if (data.IsSuccess)
                {
                    result.WithValue(value: data.Value!);
                    result.WithSuccess("ok");
                }
                else
                {
                    result.WithErrors(data.Errors);
                }
            }
            catch (HttpRequestException ex)
            {
                var msg = ex.Message;
                if (ex.InnerException != null && !string.IsNullOrEmpty(ex.InnerException.Message))
                {
                    msg += $", Inner: {ex.InnerException.Message}";
                }
                _logger.Error($"{GetThis()}: {msg}");
                //
                result.WithError(errorMessage: msg);
            }
            catch (Exception ex)
            {
                var msg = ex.Message;
                if (ex.InnerException != null && !string.IsNullOrEmpty(ex.InnerException.Message))
                {
                    msg += $", Inner: {ex.InnerException.Message}";
                }
                _logger.Error($"{GetThis()}: {msg}");
                //
                result.WithError(errorMessage: msg);
            }
            finally
            {
                client.Dispose();
            }

            return result.ConvertToDtxResult();
        }

        private async Task<Result<ProductResponseModel>> ProductInsertAsync(string token, string shopCode, Product product)
        {
            var result = new FluentResults.Result<ProductResponseModel>();
            if (_settings == null)
            {
                _logger.Error($"{GetThis()}: Settings not found!");
                result.WithError(errorMessage: $"{GetThis()}: Settings not found!");
                return result.ConvertToDtxResult();
            }

            string apiUrl = $"{_settings.BaseApiUrl}/api/product/insert";
            using HttpClient client = new HttpClient();
            try
            {
                FromBody_ProductInsert model = new FromBody_ProductInsert
                {
                    token = token,
                    shopCode = shopCode,
                    product = product
                };
                string json = JsonConvert.SerializeObject(model);
                var request = new HttpRequestMessage(HttpMethod.Post, apiUrl);
                var content = new StringContent(json, null, "application/json");
                request.Content = content;
                var response = await client.SendAsync(request);
                //response.EnsureSuccessStatusCode();
                var responseBody = await response.Content.ReadAsStringAsync();
                var data = JsonConvert.DeserializeObject<ApiResponse<ProductResponseModel>>(responseBody);
                if (data is null)
                {
                    result.WithError(errorMessage: $"{GetThis()}: Error in Deserialize Object!");
                    return result.ConvertToDtxResult();
                }
                if (data.IsSuccess)
                {
                    result.WithValue(value: data.Value!);
                    result.WithSuccess("ok");
                }
                else
                {
                    result.WithErrors(data.Errors);
                }
            }
            catch (HttpRequestException ex)
            {
                var msg = ex.Message;
                if (ex.InnerException != null && !string.IsNullOrEmpty(ex.InnerException.Message))
                {
                    msg += $", Inner: {ex.InnerException.Message}";
                }
                _logger.Error($"{GetThis()}: {msg}");
                //
                result.WithError(errorMessage: msg);
            }
            catch (Exception ex)
            {
                var msg = ex.Message;
                if (ex.InnerException != null && !string.IsNullOrEmpty(ex.InnerException.Message))
                {
                    msg += $", Inner: {ex.InnerException.Message}";
                }
                _logger.Error($"{GetThis()}: {msg}");
                //
                result.WithError(errorMessage: msg);
            }
            finally
            {
                client.Dispose();
            }

            return result.ConvertToDtxResult();
        }

        private async Task<Result<InformationModel>> AllInfoAsync(string token, string productCode)
        {
            var result = new FluentResults.Result<InformationModel>();
            if (_settings == null)
            {
                _logger.Error($"{GetThis()}: Settings not found!");
                result.WithError(errorMessage: $"{GetThis()}: Settings not found!");
                return result.ConvertToDtxResult();
            }

            string apiUrl = $"{_settings.BaseApiUrl}/api/information/all-info";
            using HttpClient client = new HttpClient();
            try
            {
                FromBody_AllInfo model = new FromBody_AllInfo
                {
                    productCode = productCode,
                    token = token,
                };
                string json = JsonConvert.SerializeObject(model);
                var request = new HttpRequestMessage(HttpMethod.Post, apiUrl);
                var content = new StringContent(json, null, "application/json");
                request.Content = content;
                var response = await client.SendAsync(request);
                //response.EnsureSuccessStatusCode();
                var responseBody = await response.Content.ReadAsStringAsync();
                var data = JsonConvert.DeserializeObject<ApiResponse<InformationModel>>(responseBody);
                if (data is null)
                {
                    result.WithError(errorMessage: $"{GetThis()}: Error in Deserialize Object!");
                    return result.ConvertToDtxResult();
                }
                if (data.IsSuccess)
                {
                    result.WithValue(value: data.Value!);
                    result.WithSuccess("ok");
                }
                else
                {
                    result.WithErrors(data.Errors);
                }
            }
            catch (HttpRequestException ex)
            {
                var msg = ex.Message;
                if (ex.InnerException != null && !string.IsNullOrEmpty(ex.InnerException.Message))
                {
                    msg += $", Inner: {ex.InnerException.Message}";
                }
                _logger.Error($"{GetThis()}: {msg}");
                //
                result.WithError(errorMessage: msg);
            }
            catch (Exception ex)
            {
                var msg = ex.Message;
                if (ex.InnerException != null && !string.IsNullOrEmpty(ex.InnerException.Message))
                {
                    msg += $", Inner: {ex.InnerException.Message}";
                }
                _logger.Error($"{GetThis()}: {msg}");
                //
                result.WithError(errorMessage: msg);
            }
            finally
            {
                client.Dispose();
            }

            return result.ConvertToDtxResult();
        }

        public async Task<Result<string>> GetlastCrawlerDataAsync()
        {
            var result = new FluentResults.Result<string>();

            if (_settings == null)
            {
                _logger.Error($"{GetThis()}: Settings not found!");
                result.WithError(errorMessage: $"{GetThis()}: Settings not found!");
                return result.ConvertToDtxResult();
            }

            string apiUrl = $"{_settings.BaseApiUrl}/api/tools/get-last-crawler";
            using HttpClient client = new HttpClient();
            try
            {
                var request = new HttpRequestMessage(HttpMethod.Get, apiUrl);
                var response = await client.SendAsync(request);
                response.EnsureSuccessStatusCode();
                var responseBody = await response.Content.ReadAsStringAsync();
                var data = JsonConvert.DeserializeObject<ApiResponse<string>>(responseBody);
                if (data is null)
                {
                    result.WithError(errorMessage: $"{GetThis()}: Error in Deserialize Object!");
                    return result.ConvertToDtxResult();
                }
                if (data.IsSuccess)
                {
                    result.WithValue(value: data.Value!);
                    result.WithSuccess("ok");
                }
                else
                {
                    result.WithErrors(data.Errors);
                }
            }
            catch (HttpRequestException ex)
            {
                var msg = ex.Message;
                if (ex.InnerException != null && !string.IsNullOrEmpty(ex.InnerException.Message))
                {
                    msg += $", Inner: {ex.InnerException.Message}";
                }
                _logger.Error($"{GetThis()}: {msg}");
                //
                result.WithError(errorMessage: msg);
            }
            catch (Exception ex)
            {
                var msg = ex.Message;
                if (ex.InnerException != null && !string.IsNullOrEmpty(ex.InnerException.Message))
                {
                    msg += $", Inner: {ex.InnerException.Message}";
                }
                _logger.Error($"{GetThis()}: {msg}");
                //
                result.WithError(errorMessage: msg);
            }
            finally
            {
                client.Dispose();
            }

            return result.ConvertToDtxResult();
        }

        public async Task<Result<string>> GetProductInformationAsync(string productCode)
        {
            var result = new FluentResults.Result<string>();

            if (_settings == null)
            {
                _logger.Error($"{GetThis()}: Settings not found!");
                result.WithError(errorMessage: $"{GetThis()}: Settings not found!");
                return result.ConvertToDtxResult();
            }

            string apiUrl = $"{_settings.BaseApiUrl}/api/tools/get-product-info";
            using HttpClient client = new HttpClient();
            try
            {
                //
                FromBody_ProductInfo model = new FromBody_ProductInfo
                {
                    productCode = productCode
                };
                string json = JsonConvert.SerializeObject(model);
                var request = new HttpRequestMessage(HttpMethod.Post, apiUrl);
                var content = new StringContent(json, null, "application/json");
                request.Content = content;
                var response = await client.SendAsync(request);
                response.EnsureSuccessStatusCode();
                var responseBody = await response.Content.ReadAsStringAsync();
                var data = JsonConvert.DeserializeObject<ApiResponse<string>>(responseBody);
                if (data is null)
                {
                    result.WithError(errorMessage: $"{GetThis()}: Error in Deserialize Object!");
                    return result.ConvertToDtxResult();
                }
                if (data.IsSuccess)
                {
                    result.WithValue(value: data.Value!);
                    result.WithSuccess("ok");
                }
                else
                {
                    result.WithErrors(data.Errors);
                }

            }
            catch (HttpRequestException ex)
            {
                var msg = ex.Message;
                if (ex.InnerException != null && !string.IsNullOrEmpty(ex.InnerException.Message))
                {
                    msg += $", Inner: {ex.InnerException.Message}";
                }
                _logger.Error($"{GetThis()}: {msg}");
                //
                result.WithError(errorMessage: msg);
            }
            catch (Exception ex)
            {
                var msg = ex.Message;
                if (ex.InnerException != null && !string.IsNullOrEmpty(ex.InnerException.Message))
                {
                    msg += $", Inner: {ex.InnerException.Message}";
                }
                _logger.Error($"{GetThis()}: {msg}");
                //
                result.WithError(errorMessage: msg);
            }
            finally
            {
                client.Dispose();
            }

            return result.ConvertToDtxResult();
        }

        public async Task<Result<string>> ChangeAllProductStockAsync()
        {
            var result = new FluentResults.Result<string>();

            if (_settings == null)
            {
                _logger.Error($"{GetThis()}: Settings not found!");
                result.WithError(errorMessage: $"{GetThis()}: Settings not found!");
                return result.ConvertToDtxResult();
            }

            string apiUrl = $"{_settings.BaseApiUrl}/api/tools/change-all-product-stock";
            using HttpClient client = new HttpClient();
            try
            {
                FromBody_ChangeAllProductStock model = new FromBody_ChangeAllProductStock
                {
                    shopCode = _settings.ShopCode,
                    token = _settings.SnappShopToken,
                    stock = 0
                };
                string json = JsonConvert.SerializeObject(model);
                var request = new HttpRequestMessage(HttpMethod.Post, apiUrl);
                var content = new StringContent(json, null, "application/json");
                request.Content = content;
                var response = await client.SendAsync(request);
                response.EnsureSuccessStatusCode();
                var responseBody = await response.Content.ReadAsStringAsync();
                var data = JsonConvert.DeserializeObject<ApiResponse<string>>(responseBody);
                if (data is null)
                {
                    result.WithError(errorMessage: $"{GetThis()}: Error in Deserialize Object!");
                    return result.ConvertToDtxResult();
                }
                if (data.IsSuccess)
                {
                    result.WithValue(value: data.Value!);
                    result.WithSuccess("ok");
                }
                else
                {
                    result.WithErrors(data.Errors);
                }

            }
            catch (HttpRequestException ex)
            {
                var msg = ex.Message;
                if (ex.InnerException != null && !string.IsNullOrEmpty(ex.InnerException.Message))
                {
                    msg += $", Inner: {ex.InnerException.Message}";
                }
                _logger.Error($"{GetThis()}: {msg}");
                //
                result.WithError(errorMessage: msg);
            }
            catch (Exception ex)
            {
                var msg = ex.Message;
                if (ex.InnerException != null && !string.IsNullOrEmpty(ex.InnerException.Message))
                {
                    msg += $", Inner: {ex.InnerException.Message}";
                }
                _logger.Error($"{GetThis()}: {msg}");
                //
                result.WithError(errorMessage: msg);
            }
            finally
            {
                client.Dispose();
            }

            return result.ConvertToDtxResult();
        }

        public async Task<string> GetCrawlerServiceStatusAsync()
        {
            string sheetId = _settings.SpreadSheetId;
            string sheetrange = "!B2";
            string sheetTitle = _settings.SpreadSheetName;
            var result = await _googleSheet.ReadCellAsync(sheetTitle, sheetrange, sheetId);
            if (!result.IsNullOrEmpty())
            {
                return (bool.Parse(result) ? "ON" : "OFF");
            }
            return "Error!";
        }

        public async Task<string> SetCrawlerServiceStatusAsync(bool status)
        {
            string sheetId = _settings.SpreadSheetId;
            string sheetrange = "!B2";
            string sheetTitle = _settings.SpreadSheetName;
            string NewValue = status ? "TRUE" : "FALSE";
            if (await _googleSheet.UpdateCellAsync(NewValue, sheetTitle, sheetrange, sheetId))
            {
                return (bool.Parse(NewValue.ToLower()) ? "ON" : "OFF");
            }
            return "Error!";
        }

        #region Not Use
        private async Task<Result<CategoryModel>> GetCategoriesAsync(string token, string shopCode)
        {
            var result = new FluentResults.Result<CategoryModel>();

            if (_settings == null)
            {
                _logger.Error($"{GetThis()}: Settings not found!");
                result.WithError(errorMessage: $"{GetThis()}: Settings not found!");
                return result.ConvertToDtxResult();
            }

            string apiUrl = $"{_settings.BaseApiUrl}/api/information/get-categories";
            using HttpClient client = new HttpClient();
            try
            {
                FromBody_GetCategories model = new FromBody_GetCategories
                {
                    shopCode = shopCode,
                    token = token,
                };
                string json = JsonConvert.SerializeObject(model);
                var request = new HttpRequestMessage(HttpMethod.Post, apiUrl);
                var content = new StringContent(json, null, "application/json");
                request.Content = content;
                var response = await client.SendAsync(request);
                //response.EnsureSuccessStatusCode();
                var responseBody = await response.Content.ReadAsStringAsync();
                var data = JsonConvert.DeserializeObject<ApiResponse<CategoryModel>>(responseBody);
                if (data is null)
                {
                    result.WithError(errorMessage: $"{GetThis()}: Error in Deserialize Object!");
                    return result.ConvertToDtxResult();
                }
                if (data.IsSuccess)
                {
                    result.WithValue(value: data.Value!);
                    result.WithSuccess("ok");
                }
                else
                {
                    result.WithErrors(data.Errors);
                }
            }
            catch (HttpRequestException ex)
            {
                var msg = ex.Message;
                if (ex.InnerException != null && !string.IsNullOrEmpty(ex.InnerException.Message))
                {
                    msg += $", Inner: {ex.InnerException.Message}";
                }
                _logger.Error($"{GetThis()}: {msg}");
                //
                result.WithError(errorMessage: msg);
            }
            catch (Exception ex)
            {
                var msg = ex.Message;
                if (ex.InnerException != null && !string.IsNullOrEmpty(ex.InnerException.Message))
                {
                    msg += $", Inner: {ex.InnerException.Message}";
                }
                _logger.Error($"{GetThis()}: {msg}");
                //
                result.WithError(errorMessage: msg);
            }
            finally
            {
                client.Dispose();
            }

            return result.ConvertToDtxResult();
        }
        #endregion
    }
}
