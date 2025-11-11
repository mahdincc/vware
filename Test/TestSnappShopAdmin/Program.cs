using System;
using System.Collections.Generic;
using System.Linq;
using Application.Persistence;
using GiliX.Common;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using SnappShopAdmin.Enums;
using SnappShopAdmin.Models;
using SnappShopAdmin.Options;
using SnappShopAdmin.Services;
using TestSnappShopAdmin.Models;

namespace TestSnappShopAdmin
{
    internal class Program
    {
        private static List<string> _urls = new List<string>();

        private static string _token = string.Empty;

        private static IServiceProvider _serviceProvider = default!;

        private static IConfiguration _configuration = default!;

        private static SnappShopOptions _snappShopOptions = new();

        private static string VendorId => _snappShopOptions?.VendorId ?? string.Empty;

        private static string? _dbReadinessMessage;

        private static string? _vendorMessage;

        private static void InitializeApplication()
        {
            if (_serviceProvider != null)
            {
                return;
            }

            var environment = Environment.GetEnvironmentVariable("DOTNET_ENVIRONMENT")
                              ?? Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT")
                              ?? "Production";

            var configurationBuilder = new ConfigurationBuilder()
                .SetBasePath(AppContext.BaseDirectory)
                .AddJsonFile("appsettings.json", optional: true, reloadOnChange: true)
                .AddJsonFile($"appsettings.{environment}.json", optional: true, reloadOnChange: true)
                .AddEnvironmentVariables();

            _configuration = configurationBuilder.Build();

            var services = new ServiceCollection();
            services.AddSingleton<IConfiguration>(_configuration);
            services.AddOptions();
            services.Configure<SnappShopOptions>(_configuration.GetSection("SnappShop"));
            services.AddTransient<LoginService>();
            services.AddTransient<InformationService>();
            services.AddTransient<SnappShopAdmin.Services.ProductService>();
            services.AddTransient<OrderService>();

            _serviceProvider = services.BuildServiceProvider();

            _snappShopOptions = _serviceProvider.GetRequiredService<IOptions<SnappShopOptions>>().Value ?? new SnappShopOptions();
            if (!string.IsNullOrWhiteSpace(_snappShopOptions.Token))
            {
                _token = _snappShopOptions.Token;
            }

            _dbReadinessMessage = BuildDatabaseReadinessMessage(_configuration);
            _vendorMessage = string.IsNullOrWhiteSpace(VendorId)
                ? "[Config] Warning: SnappShop:VendorId is not configured."
                : $"[Config] Vendor: {VendorId}";
        }

        private static T GetService<T>() where T : notnull
        {
            return _serviceProvider.GetRequiredService<T>();
        }

        public static async Task Main(string[] args)
        {
            InitializeApplication();
        init:
            ConsoleKey input;
            do
            {
                Console.Clear();
                if (!string.IsNullOrEmpty(_dbReadinessMessage))
                {
                    Console.WriteLine(_dbReadinessMessage);
                }
                if (!string.IsNullOrEmpty(_vendorMessage))
                {
                    Console.WriteLine(_vendorMessage);
                }
                Console.WriteLine();
                Console.Write("Welcome to ");
                Console.BackgroundColor = ConsoleColor.Red;
                Console.ForegroundColor = ConsoleColor.White;
                Console.Write("V Ware");
                Console.ResetColor();
                Console.Write(" add product(s) to admin panel.");
                Console.WriteLine();
                Console.WriteLine();
                Console.WriteLine("Main Menu:");
                Console.WriteLine("---------------------------------------------------");
                Console.WriteLine(" P => Add A Product.");
                Console.WriteLine(" G => Add A Group Of Products.");
                Console.WriteLine(" D => Disable All Products.");
                Console.WriteLine(" E => Enable All Products.");
                Console.WriteLine(" Q => Quit!");
                Console.WriteLine("---------------------------------------------------");
                Console.WriteLine("Please select an option (choose P, G, D, E or Q): ");
                input = Console.ReadKey(true).Key;
            } while (input != ConsoleKey.P && input != ConsoleKey.G && input != ConsoleKey.D && input != ConsoleKey.E && input != ConsoleKey.Q);

            string? groupLink = null;

            string? singelLink = null;

            List<string>? guaranteeIdsOverride = null;

            if (input == ConsoleKey.Q)
            {
                Environment.Exit(0);
                return;
            }

            if (input == ConsoleKey.G || input == ConsoleKey.P || input == ConsoleKey.D || input == ConsoleKey.E)
            {
                if (_token.IsNullOrEmpty())
                {
                inja:
                    Console.WriteLine();
                    Console.Write("Please enter your phone number (e.g. 09123456789):  ");
                    var phoneNumber = Console.ReadLine();
                    long phoneCheck = 0;
                    long.TryParse(phoneNumber, out phoneCheck);
                    if (phoneCheck <= 0)
                    {
                        Console.WriteLine();
                        Console.WriteLine("Phone number must be a number!");
                        goto inja;
                    }

                    LoginService loginService = new LoginService();
                    await loginService.PreLoginAsync(phoneNumber!);

                inja2:
                    Console.WriteLine();
                    Console.Write("Please enter SnapShop OTP:  ");
                    var otp = Console.ReadLine();
                    if (otp.IsNullOrEmpty())
                    {
                        Console.WriteLine();
                        Console.WriteLine("OTP is empaty!");
                        goto inja2;
                    }

                    var data = await loginService.OtpLoginAsync(phoneNumber!, otp!);
                    if (data.IsSuccess)
                    {
                        _token = data.Value.Token;
                    }
                    else
                    {
                        string msg = GetAllResultErrorMessages(data.Errors);
                        Console.WriteLine();
                        Console.WriteLine(msg);
                        return;
                    }
                }
            }

            switch (input)
            {
                case ConsoleKey.G:
                aval:
                    Console.WriteLine();
                    Console.Write("Please enter a category link:  ");
                    groupLink = Console.ReadLine();
                    if (groupLink.IsNullOrEmpty())
                    {
                        Console.Clear();
                        Console.WriteLine();
                        Console.WriteLine("the link is empaty!");
                        goto aval;
                    }
                    guaranteeIdsOverride = RequestGuaranteeIdsFromUser();
                    break;

                case ConsoleKey.P:
                aval2:
                    Console.WriteLine();
                    Console.Write("Please enter a link:  ");
                    singelLink = Console.ReadLine();
                    if (singelLink.IsNullOrEmpty())
                    {
                        Console.Clear();
                        Console.WriteLine();
                        Console.WriteLine("the link is empaty!");
                        goto aval2;
                    }
                    guaranteeIdsOverride = RequestGuaranteeIdsFromUser();
                    break;

                case ConsoleKey.D:
                    singelLink = "";
                    groupLink = "";
                    await DisableAllAsync(Status.InActive);
                    Console.WriteLine("Press any key to Exit.");
                    Console.ReadKey();
                    break;

                case ConsoleKey.E:
                    singelLink = "";
                    groupLink = "";
                    await DisableAllAsync(Status.Active);
                    Console.WriteLine("Press any key to Exit.");
                    Console.ReadKey();
                    break;
            }

            //var urls = _urls;
            if (!singelLink.IsNullOrEmpty())
            {
                if (_urls.Count <= 0)
                {
                    _urls = new List<string>();
                    _urls.Add(singelLink);
                }
                await InsertAsync(_urls, guaranteeIdsOverride: guaranteeIdsOverride);
            }
            else if (!groupLink.IsNullOrEmpty())
            {
                var urls = await InsertGroup(groupLink!);
                await InsertAsync(urls, groupLink, guaranteeIdsOverride);
            }

            Console.WriteLine();
            Console.WriteLine();
            Console.BackgroundColor = ConsoleColor.Red;
            Console.ForegroundColor = ConsoleColor.White;
            Console.WriteLine("The Task is Done.");
            Console.ResetColor();
            Console.WriteLine();
            Console.WriteLine(" M => Return to Main Menu.");
            Console.WriteLine(" Q => Quit!");
            Console.WriteLine();
            Console.WriteLine("Please select an option (choose M or Q): ");
            do
            {
                input = Console.ReadKey(true).Key;
            } while (input != ConsoleKey.M && input != ConsoleKey.Q);

            switch (input)
            {
                case ConsoleKey.M:
                    goto init;

                case ConsoleKey.Q:
                    return;
            }
            return;
        }

        private static async Task InsertAsync(List<string> urls, string? mainLink = null, List<string>? guaranteeIdsOverride = null)
        {
            urls = urls.Distinct().ToList();
            string brand = "";
            string category = "";
            if (!mainLink.IsNullOrEmpty())
            {
                var urlInfo = mainLink!.Split('/');
                brand = urlInfo[urlInfo.Length - 1];
                category = urlInfo[urlInfo.Length - 2];
            }

            List<string> errorList = new List<string>();
            int index = 1;
            Console.WriteLine($"All Links: {urls.Count}");
            int indexLink = 1;
            var informationService = GetService<InformationService>();
            var productService = GetService<ProductService>();
            var overrideGuaranteeIds = guaranteeIdsOverride is { Count: > 0 } ? guaranteeIdsOverride : null;
            foreach (var url in urls)
            {
                try
                {
                    var productId = url.Split('-').Last();

                    var resultInfo = await informationService.SearchInfoAsync(_token, productId);
                    if (resultInfo != null && resultInfo.IsSuccess)
                    {
                        var productCode = resultInfo.Value.Data.First().ProductCode;

                        await Task.Delay(1000);
                        var information = await informationService.AllInfoAsync(_token, productCode);

                        var WarrantyList = information.Value.Data.Warranties;
                        var warrantyId = WarrantyList.FirstOrDefault(q => q.CompanyTitle == "شرکتی" && q.Duration.Contains("18"))?.Id;

                        if (warrantyId == null)
                        {
                            warrantyId = WarrantyList.FirstOrDefault(q => q.CompanyTitle == "اسنپ شاپ" && q.Duration.Contains("1"))?.Id;
                            if (warrantyId == null)
                            {
                                continue;
                            }
                        }

                        //long price = information.Value.Data.BuyBox.Price ?? 1_000_000_000;
                        long price = information.Value.Data.BuyBox ?? 999_999_999;
                        if (price == 0)
                        {
                            price = 999_999_999;
                        }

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

                                var Product = new Product
                                {
                                    LeadTime = 1,
                                    PackagingHeight = 30,
                                    PackagingLength = 30,
                                    PackagingWeight = 300,
                                    PackagingWidth = 30,
                                    HasExpressDelivery = true,
                                    Stock = 1,
                                    Capacity = 1,
                                    Sku = $"New-{category}-{brand}-0{index}",
                                    Variations = variations,
                                    Price = price,
                                    ProductId = productCode,
                                };

                                if (overrideGuaranteeIds is { Count: > 0 })
                                {
                                    Product.GuaranteeIds = new List<string>(overrideGuaranteeIds);
                                }
                                else if (!string.IsNullOrWhiteSpace(warrantyId))
                                {
                                    Product.WarrantyId = warrantyId;
                                }

                                await Task.Delay(1000);
                                var pCode = await productService.ProductInsertAsync(_token, VendorId, Product);

                                //
                                if (pCode != null && pCode.IsSuccess)
                                {
                                    string productID = pCode.Value.InventoryProductId;
                                    await Task.Delay(1000);
                                    var ret = await productService.ProductChangeStatusAsync(_token, Status.InActive, VendorId, productID);
                                    Console.WriteLine($"{indexLink} - {index} - {url} - {ret.IsSuccess} - Product ID: {productID}");
                                                        //3 - 13 -
                                    // Save 2 DB
                                    await SaveSnappShopProductToDB(url, _token, VendorId, productID);
                                }
                                else if (pCode != null && pCode.IsFailed)
                                {
                                    string errMsg = "";
                                    foreach (var err in pCode.Errors)
                                    {
                                        errMsg += err + ", ";
                                    }
                                    Console.WriteLine($"{indexLink} - {index} - {url} - False - {errMsg}");
                                    errorList.Add($"{index} - False - {errMsg} - {url}");
                                }
                                index++;
                            }
                        }
                        else
                        {
                            var Product = new Product
                            {
                                LeadTime = 1,
                                PackagingHeight = 30,
                                PackagingLength = 30,
                                PackagingWeight = 300,
                                PackagingWidth = 30,
                                HasExpressDelivery = true,
                                Stock = 1,
                                Capacity = 1,
                                Sku = $"New-{category}-{brand}-0{index}",
                                Variations = [],
                                Price = price,
                                ProductId = productCode,
                            };

                            if (overrideGuaranteeIds is { Count: > 0 })
                            {
                                Product.GuaranteeIds = new List<string>(overrideGuaranteeIds);
                            }
                            else if (!string.IsNullOrWhiteSpace(warrantyId))
                            {
                                Product.WarrantyId = warrantyId;
                            }

                            await Task.Delay(1000);
                            var pCode = await productService.ProductInsertAsync(_token, VendorId, Product);

                            //
                            if (pCode != null && pCode.IsSuccess)
                            {
                                string productID = pCode.Value.InventoryProductId;
                                await Task.Delay(1000);
                                var ret = await productService.ProductChangeStatusAsync(_token, Status.InActive, VendorId, productID);
                                Console.WriteLine($"{indexLink} - {index} - {url} - {ret.IsSuccess} - Product ID: {productID}");

                                // Save 2 DB
                                await SaveSnappShopProductToDB(url, _token, VendorId, productID);
                            }
                            else if (pCode != null && pCode.IsFailed)
                            {
                                string errMsg = "";
                                foreach (var err in pCode.Errors)
                                {
                                    errMsg += err + ", ";
                                }
                                Console.WriteLine($"{indexLink} - {index} - {url} - False - {errMsg}");
                                errorList.Add($"{index} - False - {errMsg} - {url}");
                            }
                            index++;
                        }
                    }
                }
                catch (Exception ex) 
                {
                    string err = $"{GetAllErrorMessages(ex)}";
                    Console.WriteLine(err);
                    errorList.Add(err);
                }
                Console.WriteLine($"{indexLink} - Completed : {url}");
                indexLink++;
            }
            if (errorList.Count > 0)
            {
                string fileName = $"{DateTime.Now.ToString("yyyyMMdd-HHmmss")}-InsertProducts-Errors.txt";
                File.WriteAllLines(@"C:\Logs\" + fileName, errorList);
            }
            index--;
            Console.WriteLine($"Finished: {index}");
        }

        private static async Task DisableAllAsync(SnappShopAdmin.Enums.Status status)
        {
            List<ProductList_Data> productListData = new List<ProductList_Data>();
            List<string> productLinkList = new List<string>();
            var informationService = GetService<InformationService>();
            //var categories = await informationService.GetCategoriesAsync(_token, VendorId);
            //if (categories.IsSuccess)
            //{
            //string catIdMobile = categories.Value.Data.FirstOrDefault(q => q.Title.Equals("موبایل"))?.Id!;
            //string catIdWearableGadget = categories.Value.Data.FirstOrDefault(q => q.Title.Equals("ساعت هوشمند"))?.Id!;
            //string catIdHeadset = categories.Value.Data.FirstOrDefault(q => q.Title.Equals("هدفون، ایرفون، هدست و میکروفون"))?.Id!;
            //string catIdTablet = categories.Value.Data.FirstOrDefault(q => q.Title.Equals("تبلت"))?.Id!;

            var productService = GetService<ProductService>();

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
                var pList = await productService.ProductListAsync(_token, VendorId, 1, categoryId: categoryId);
                if (pList.IsSuccess && pList.Value.Data != null)
                {
                    productListData = productListData.Concat(pList.Value.Data!).ToList();
                    if (pList.Value.Meta.Pagination.TotalPages > 1)
                    {
                        for (int i = 2; i <= pList.Value.Meta.Pagination.TotalPages; i++)
                        {
                            pList = await productService.ProductListAsync(_token, VendorId, i, categoryId: categoryId);
                            if (pList.IsSuccess)
                            {
                                productListData = productListData.Concat(pList.Value.Data!).ToList();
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
                    Console.WriteLine($"{msg}");
                }
            }

            if (status == Status.Active)
            {
                productLinkList = productListData
                .Where(p => !p.Active)
                .Select(p => p.Id)
                .Distinct()
                .ToList();
            }
            else if (status == Status.InActive) 
            {
                productLinkList = productListData
                  .Where(p => p.Active)
                  .Select(p => p.Id)
                  .Distinct()
                  .ToList();
            }
            

            Console.WriteLine($"All Products: {productLinkList.Count}");
            int index = 1;
            foreach (var productId in productLinkList)
            {
                var result = await productService.ProductChangeStatusAsync(_token, status, VendorId, productId);
                if (result.IsSuccess)
                {
                    Console.WriteLine($"{index} - {productId} -> {status.ToString()} -> OK");
                }
                else
                {
                    Console.WriteLine($"{index} - {productId} -> {status.ToString()} -> Error: {GetAllResultErrorMessages(result.Errors)}");
                }
                index++;
            }

            Console.WriteLine(productLinkList.Count + " Done!");
            Console.WriteLine();
            //Console.WriteLine("Press any key to Exit.");
            //Console.ReadKey();
            //}
            //else
            //{
            //    foreach (var err in categories.Errors)
            //    {
            //        Console.WriteLine(err);
            //    }
            //}
        }

        private static string BuildDatabaseReadinessMessage(IConfiguration configuration)
        {
            var connectionString = configuration.GetConnectionString("LocalDb");
            if (string.IsNullOrWhiteSpace(connectionString))
            {
                return "[DB] SKIPPED (no LocalDb connection string configured).";
            }

            try
            {
                var builder = new SqlConnectionStringBuilder(connectionString)
                {
                    ConnectTimeout = 3
                };

                using var conn = new SqlConnection(builder.ConnectionString);
                conn.Open();
                conn.Close();
                return "[DB] OK";
            }
            catch (Exception ex)
            {
                return "[DB] FAILED: " + ex.Message;
            }
        }

        private static string GetAllResultErrorMessages(IReadOnlyList<string> errorLst)
        {
            string msg = "Error: ";
            foreach (var err in errorLst)
            {
                if (!err.Trim().IsNullOrEmpty())
                {
                    msg += ", " + err;
                }
            }
            return msg;
        }

        private static async Task<List<string>> InsertGroup(string url)
        {
            Console.WriteLine("Start Get Link");

            string pageType = "category";
            string brand = "";
            string category = "";

            var urlInfo = url.Replace("https://snappshop.ir/category/", "").Split('/');
            category = urlInfo[0];
            if (urlInfo.Length == 2) 
            {
                brand = urlInfo[1];
                pageType = "category_brand";
            }

            List<string> linkList = new List<string>();
            var Data = await GetLink(0, brand, category, pageType);
            if (Data != null)
            {
                foreach (var item in Data.Items)
                {
                    linkList.Add($"https://snappshop.ir{item.Href.Replace("?nip", "").Trim()}");
                }
                int page = Data.Pagination.TotalPages;
                Console.WriteLine("Total Page: " + page);

                Console.WriteLine("compeleted Page: 1");
 
                if (page > 0)
                {
                    for (int i = 1; i < page; i++)
                    {
                        await Task.Delay(500);
                        Data = await GetLink(i, brand, category, pageType);
                        if (Data != null)
                        {
                            foreach (var item in Data.Items)
                            {
                                linkList.Add($"https://snappshop.ir{item.Href.Replace("?nip", "").Trim()}");
                            }
                        }
                        Console.WriteLine("compeleted Page: " + (i + 1));
                    }
                }
            }

            Console.WriteLine("End Get Link");

            return linkList;
        }

        private static async Task<SnappShopData?> GetLink(int skip, string brand, string category, string pageType)
        {
            SnappShopData? data = null;

            string baseUrl = string.IsNullOrWhiteSpace(_snappShopOptions.BaseUrl)
                ? "https://apix.snappshop.ir"
                : _snappShopOptions.BaseUrl.TrimEnd('/');
            string link = $"{baseUrl}/landing/v2?lat=35.7029792&lng=51.4285116";
            using var client = new HttpClient();
            var request = new HttpRequestMessage(HttpMethod.Post, link);

            //string brand = "samsung";
            //brand = "xiaomi";

            var model = new Dictionary<string, object>
            {
                { "skip", skip },
                { "is_available", true },
                { "slug", category },
                { "render", 3 },
                { "page_type", pageType }
            };

            if (!brand.IsNullOrEmpty())
            {
                model["slug_2"] = brand;
            }

            //RequestSnappShopData model = new RequestSnappShopData
            //{
            //    Skip = skip,
            //    IsAvailable = true,
            //    Slug = category,
            //    Slug2 = brand,
            //    Render = 3,
            //    PageType = "category_brand"
            //};
            string json = JsonConvert.SerializeObject(model);
            var content = new StringContent(json, null, "application/json");
            request.Content = content;
            var response = await client.SendAsync(request);
            //response.EnsureSuccessStatusCode();
            string jsonContent = await response.Content.ReadAsStringAsync();
            JObject jsonObject = JObject.Parse(jsonContent);
            JArray structureArray = (JArray)jsonObject["data"]!["structure"]!;
            var filteredSections = structureArray
                .Where(section => section["section_type"] != null && section["section_type"]!.ToString() == "plp")
                .Select(section => new
                {
                    Pagination = section["pagination"],
                    Items = section["items"]
                })
                .ToList();
            string resultJson = JsonConvert.SerializeObject(filteredSections, Formatting.Indented);
            var DataList = JsonConvert.DeserializeObject<List<SnappShopData>>(resultJson);
            data = DataList!.FirstOrDefault();
            return data;
        }

        private static string GetAllErrorMessages(Exception ex)
        {
            var msg = ex.Message;
            if (ex.InnerException != null && !string.IsNullOrEmpty(ex.InnerException.Message))
            {
                msg += $", Inner: {ex.InnerException.Message}";
            }
            return msg;
        }

        private static List<string>? RequestGuaranteeIdsFromUser()
        {
            Console.WriteLine();
            Console.Write("Enter warranty IDs (comma-separated) or leave empty for defaults: ");
            var input = Console.ReadLine();
            if (string.IsNullOrWhiteSpace(input))
            {
                return null;
            }

            var ids = input
                .Split(',', StringSplitOptions.RemoveEmptyEntries)
                .Select(id => id.Trim())
                .Where(id => !string.IsNullOrWhiteSpace(id))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            return ids.Count > 0 ? ids : null;
        }

        private static async Task SaveSnappShopProductToDB(string url, string token, string shopCode, string productId)
        {
            var connectionString = _configuration.GetConnectionString("LocalDb");
            if (string.IsNullOrWhiteSpace(connectionString))
            {
                connectionString = "Server=.;User ID=sa;Password=A1234a1@1;Database=VWareDB;MultipleActiveResultSets=true;TrustServerCertificate=True;";
            }

            await using ApplicationDbContext dbContext = new ApplicationDbContext(connectionString!);

            try
            {
                var productService = GetService<ProductService>();
                var productInfo = await productService.ProductInfoAsync(token, shopCode, productId);
                if (productInfo.IsSuccess) 
                {
                    if (productInfo != null && productInfo.Value != null) 
                    {
                        var product = productInfo.Value.Data;
                        Domains.SnappShopProduct snappShopProduct = new Domains.SnappShopProduct
                        {
                            UniqId = product.Id,
                            Title = product.Title,
                            TitleEn = product.TitleEn,
                            ProductId = product.ProductId,
                            ProductNumber = product.ProductNumber,
                            ParentProductId = product.ParentProductId,
                            Sku = product.Sku,
                            Link = $"https://snappshop.ir{product.Url}",
                            CategoryId = product.Category != null ? product.Category.Id : "",
                            CategoryTitle = product.Category != null ? product.Category.Title : "",
                            WarrantyId = product.Warranty?.Id,
                            WarrantyTitle = product.Warranty?.Title,
                            Color = product.VariationAttributes?.FirstOrDefault(c => c.Attribute?.SwatchType == "color")?.Value?.Title,
                            IsActive = true
                        };
                        dbContext.SnappShopProducts.Add(snappShopProduct);
                        await dbContext.SaveChangesAsync();
                    }
                }
                else
                {
                    string err = $"Error in {url} : {GetAllResultErrorMessages(productInfo.Errors)}";
                    Console.WriteLine(err);
                }
            }
            catch (Exception ex)
            {
                string err = $"Error in {url} : {GetAllErrorMessages(ex)}";
                Console.WriteLine(err);
            }
        }
    }
}
