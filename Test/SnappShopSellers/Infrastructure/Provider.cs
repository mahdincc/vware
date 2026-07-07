using Newtonsoft.Json;
using SnappShopSellers.Model;
using System;

namespace SnappShopSellers.Infrastructure
{
    public class Provider
    {
        public async Task<SellerInfo?> GetDataAsync(string url, CrawlerOptions options)
        {
            SellerInfo? sellerInfo = null;
            var lat = "35.7035288";
            var lng = "51.4288843";

            int cnt = 0;
            bool find = false;

            while (cnt <= options.RepeatCount)
            {
                cnt++;
                using HttpClient client = new HttpClient();
                try
                {
                    List<string> urlInfo = url.Split("/").ToList();
                    string? sellerId = urlInfo.LastOrDefault();
                    if (sellerId != null)
                    {
                        string apiUrl = $"https://apix.snappshop.ir/landing/v2?lat={lat}&lng={lng}";

                        var request = new HttpRequestMessage(HttpMethod.Post, apiUrl);
                        var content = new StringContent("{ \"slug\": \""+ sellerId + "\", \"render\": 3, \"skip\": 0, \"page_type\": \"vendor\"\r\n}", null, "application/json");
                        request.Content = content;
                        var response = await client.SendAsync(request);
                        response.EnsureSuccessStatusCode();
                        var responseBody = await response.Content.ReadAsStringAsync();
                        find = true;

                        var model = JsonConvert.DeserializeObject<SnappShopModel>(responseBody);
                        if (model != null && model.Status)
                        {
                            var sellerData = model.Data;

                            var vendorInfo = sellerData.Structure.Where(q => q.SectionType == "vendor_info").First();

                            var plp = sellerData.Structure.Where(q => q.SectionType == "plp").First();

                            string categories = "";
                            if (plp.SubCategories != null)
                            {
                                foreach (var category in plp.SubCategories)
                                {
                                    if (categories != "")
                                    {
                                        categories += " | ";
                                    }
                                    categories += category.Title.Trim();
                                }
                            }
                            
                            int productsCount = plp.Pagination.Total;

                            sellerInfo = new SellerInfo()
                            {
                                Link = url,
                                Name = vendorInfo.Title,
                                Rating = vendorInfo.Rating,
                                Performance = vendorInfo.Performance.Title,
                                Categories = categories,
                                Id = vendorInfo.Id,
                                ProductsCount = productsCount
                            };
                        }
                    }
                }
                catch (HttpRequestException ex)
                {
                    var msg = $"URL: {url} - Error: {ex.Message}";
                    if (!msg.Contains("404"))
                    {
                        if (ex.InnerException != null && !string.IsNullOrEmpty(ex.InnerException.Message))
                        {
                            msg += ", Inner: " + ex.InnerException.Message;
                        }
                        //Serilog.Log.Error($"{GetThis()}: {msg}");
                    }
                    if (!msg.ToLower().Contains("too many requests"))
                    {
                        find = true;
                    }
                }
                catch (Exception ex)
                {
                    var msg = $"URL: {url} - Error: {ex.Message}";
                    if (ex.InnerException != null && !string.IsNullOrEmpty(ex.InnerException.Message))
                    {
                        msg += ", Inner: " + ex.InnerException.Message;
                    }
                    //Serilog.Log.Error($"{GetThis()}: {msg}");
                    if (!msg.ToLower().Contains("too many requests"))
                    {
                        find = true;
                    }
                }
                finally
                {
                    client.Dispose();
                }

                if (find)
                {
                    break;
                }
                else
                {
                    await Task.Delay((int)(options.Delay * 1000));
                }
            }

            return sellerInfo;
        }
    }
}
