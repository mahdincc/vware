using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading.Tasks;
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
        private static List<string> _urls = new();

        private static string _token = string.Empty;
        private static IServiceProvider _serviceProvider = default!;
        private static IConfiguration _configuration = default!;
        private static SnappShopOptions _snappShopOptions = new();

        private static string VendorId => _snappShopOptions?.VendorId ?? string.Empty;

        private static string? _dbReadinessMessage;
        private static string? _vendorMessage;

        private enum CreateOutcome { Created, Skipped, Failed }

        private static string ResolveShopCode()
        {
            var shopCodeFromConfig = _configuration?["SnappShop:ShopCode"];
            if (!string.IsNullOrWhiteSpace(shopCodeFromConfig)) return shopCodeFromConfig.Trim();
            if (!string.IsNullOrWhiteSpace(VendorId)) return VendorId.Trim();
            return "q7eWZN"; // fallback
        }

        private static void InitializeApplication()
        {
            if (_serviceProvider != null) return;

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
            services.AddSingleton(_configuration);
            services.AddOptions();
            services.Configure<SnappShopOptions>(_configuration.GetSection("SnappShop"));
            services.AddTransient<LoginService>();
            services.AddTransient<InformationService>();
            services.AddTransient<SnappShopAdmin.Services.ProductService>();
            services.AddTransient<OrderService>();

            _serviceProvider = services.BuildServiceProvider();

            _snappShopOptions = _serviceProvider.GetRequiredService<IOptions<SnappShopOptions>>().Value ?? new SnappShopOptions();
            if (!string.IsNullOrWhiteSpace(_snappShopOptions.Token))
                _token = _snappShopOptions.Token;

            _dbReadinessMessage = BuildDatabaseReadinessMessage(_configuration);

            var shopCode = ResolveShopCode();
            _vendorMessage = $"[Config] ShopCode: {shopCode}" + (string.IsNullOrWhiteSpace(VendorId) ? "" : $" | VendorId: {VendorId}");
        }

        private static T GetService<T>() where T : notnull => _serviceProvider.GetRequiredService<T>();

        public static async Task Main(string[] args)
        {
            InitializeApplication();

        init:
            ConsoleKey input;
            do
            {
                Console.Clear();
                if (!string.IsNullOrEmpty(_dbReadinessMessage)) Console.WriteLine(_dbReadinessMessage);
                if (!string.IsNullOrEmpty(_vendorMessage)) Console.WriteLine(_vendorMessage);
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
                Console.Write("Please select an option (choose P, G, D, E or Q): ");
                input = Console.ReadKey(true).Key;
            } while (input is not (ConsoleKey.P or ConsoleKey.G or ConsoleKey.D or ConsoleKey.E or ConsoleKey.Q));

            string? groupLink = null;
            string? singelLink = null;
            string? manualWarrantyId = null;

            if (input == ConsoleKey.Q) return;

            if (input is ConsoleKey.G or ConsoleKey.P or ConsoleKey.D or ConsoleKey.E)
            {
                if (_token.IsNullOrEmpty())
                {
                phoneLoop:
                    Console.WriteLine();
                    Console.Write("Please enter your phone number (e.g. 09123456789):  ");
                    var phoneNumber = Console.ReadLine();
                    if (!long.TryParse(phoneNumber, out var phoneCheck) || phoneCheck <= 0)
                    {
                        Console.WriteLine();
                        Console.WriteLine("Phone number must be a number!");
                        goto phoneLoop;
                    }

                    var loginService = GetService<LoginService>();
                    await loginService.PreLoginAsync(phoneNumber!);

                otpLoop:
                    Console.WriteLine();
                    Console.Write("Please enter SnapShop OTP:  ");
                    var otp = Console.ReadLine();
                    if (string.IsNullOrWhiteSpace(otp))
                    {
                        Console.WriteLine();
                        Console.WriteLine("OTP is empty!");
                        goto otpLoop;
                    }

                    var data = await loginService.OtpLoginAsync(phoneNumber!, otp!);
                    if (data.IsSuccess)
                        _token = data.Value.Token;
                    else
                    {
                        Console.WriteLine();
                        Console.WriteLine(GetAllResultErrorMessages(data.Errors));
                        return;
                    }
                }
            }

            switch (input)
            {
                case ConsoleKey.G:
                catLoop:
                    Console.WriteLine();
                    Console.Write("Please enter a category link:  ");
                    groupLink = Console.ReadLine();
                    if (string.IsNullOrWhiteSpace(groupLink))
                    {
                        Console.Clear();
                        Console.WriteLine();
                        Console.WriteLine("the link is empty!");
                        goto catLoop;
                    }
                    manualWarrantyId = RequestSingleWarrantyIdFromUser();
                    break;

                case ConsoleKey.P:
                prodLoop:
                    Console.WriteLine();
                    Console.Write("Please enter a link:  ");
                    singelLink = Console.ReadLine();
                    if (string.IsNullOrWhiteSpace(singelLink))
                    {
                        Console.Clear();
                        Console.WriteLine();
                        Console.WriteLine("the link is empty!");
                        goto prodLoop;
                    }
                    manualWarrantyId = RequestSingleWarrantyIdFromUser();
                    break;

                case ConsoleKey.D:
                    await DisableAllAsync(Status.InActive);
                    Console.WriteLine("Press any key to Exit.");
                    Console.ReadKey();
                    break;

                case ConsoleKey.E:
                    await DisableAllAsync(Status.Active);
                    Console.WriteLine("Press any key to Exit.");
                    Console.ReadKey();
                    break;
            }

            if (!string.IsNullOrWhiteSpace(singelLink))
            {
                if (_urls.Count == 0) _urls.Add(singelLink!);
                await InsertAsync(_urls, manualWarrantyId: manualWarrantyId);
            }
            else if (!string.IsNullOrWhiteSpace(groupLink))
            {
                var urls = await InsertGroup(groupLink!);
                await InsertAsync(urls, groupLink, manualWarrantyId);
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
            Console.Write("Please select an option (choose M or Q): ");
            do { input = Console.ReadKey(true).Key; } while (input is not (ConsoleKey.M or ConsoleKey.Q));
            if (input == ConsoleKey.M) goto init;
        }

        // ------------------------ CORE INSERT FLOW ------------------------
        private static async Task InsertAsync(List<string> urls, string? mainLink = null, string? manualWarrantyId = null)
        {
            urls = urls.Distinct().ToList();

            string brand = "";
            string category = "";
            if (!string.IsNullOrWhiteSpace(mainLink))
            {
                var parts = mainLink!.Split('/');
                if (parts.Length >= 2)
                {
                    brand = parts[^1];
                    category = parts[^2];
                }
            }

            var errorList = new List<string>();
            var index = 1;
            Console.WriteLine($"All Links: {urls.Count}");
            var indexLink = 1;

            var informationService = GetService<InformationService>();
            var productService = GetService<SnappShopAdmin.Services.ProductService>();
            var shopCode = ResolveShopCode();
            Console.WriteLine($"[Shop] Using panel: {shopCode}");

            var createdCount = 0;
            var skippedCount = 0;
            var failedCount = 0;

            foreach (var url in urls)
            {
                try
                {
                    // Parse the slug exactly: snp-xxxxxxxxxx
                    var slug = ParseSlugFromUrl(url);
                    Console.WriteLine($"[DEBUG] Parsed productId/slug: {slug}");

                    // Resolve the correct product_code by exact match on slug/url
                    var resolve = await ResolveProductCodeAsync(informationService, _token, slug);
                    if (!resolve.Success)
                    {
                        Console.WriteLine($"[FAIL] Could not resolve exact product for {url} :: {resolve.Message}");
                        failedCount++;
                        goto endOfLoop;
                    }

                    var productCode = resolve.ProductCode!;
                    Console.WriteLine($"[DEBUG] Resolved product_code={productCode}, matchedSlug={resolve.MatchedSlug}");

                    // Fetch full info for warranty/variations/price
                    await Task.Delay(400);
                    var information = await informationService.AllInfoAsync(_token, productCode);
                    if (information == null || !information.IsSuccess || information.Value?.Data == null)
                    {
                        Console.WriteLine($"[FAIL] AllInfo failed for {url}");
                        failedCount++;
                        goto endOfLoop;
                    }

                    var data = information.Value.Data;

                    // warranty selection (respect manual input)
                    string? selectedWarrantyId = NormalizeWarrantyId(manualWarrantyId);
                    if (string.IsNullOrWhiteSpace(selectedWarrantyId))
                    {
                        selectedWarrantyId =
                            data.Warranties?.FirstOrDefault(q => q.CompanyTitle == "شرکتی" && (q.Duration ?? "").Contains("18"))?.Id
                            ?? data.Warranties?.FirstOrDefault(q => q.CompanyTitle == "اسنپ شاپ" && (q.Duration ?? "").Contains("1"))?.Id;
                    }

                    if (string.IsNullOrWhiteSpace(selectedWarrantyId))
                    {
                        Console.WriteLine($"[WARN] No suitable warranty for {url}; skipping.");
                        skippedCount++;
                        goto endOfLoop;
                    }

                    Console.WriteLine($"[DEBUG] Using warranty_id={selectedWarrantyId}");

                    // price
                    long price = 999_999_999;
                    try
                    {
                        if (data.BuyBox is long bbLong) price = bbLong;
                        else if (data.BuyBox is not null)
                        {
                            var asJson = JsonConvert.SerializeObject(data.BuyBox);
                            var token = JToken.Parse(asJson);
                            var p = token["price"]?.ToObject<long?>();
                            if (p.HasValue && p.Value > 0) price = p.Value;
                        }
                    }
                    catch { /* keep fallback */ }
                    if (price <= 0) price = 999_999_999;

                    // variations (color)
                    var variationItems = data.Attributes?.Variation?.Items; // nullable
                    if (variationItems != null && variationItems.Count > 0)
                    {
                        var color = variationItems.FirstOrDefault(x => x.Title == "رنگ");
                        if (color != null && color.Items != null && color.Items.Count > 0)
                        {
                            foreach (var item in color.Items)
                            {
                                var variations = new List<Product_Variation>
                                {
                                    new Product_Variation { AttributeId = color.Id, AttributeValue = item.Id }
                                };

                                var sku = $"New-{category}-{brand}-{productCode}-{item.Id}-{index:D3}";
                                var product = BuildBaseProduct(sku, price, productCode, selectedWarrantyId, null);
                                product.Variations = variations;

                                var outcome = await CreateSingleAsync(productService, url, product, shopCode);
                                switch (outcome)
                                {
                                    case CreateOutcome.Created: createdCount++; break;
                                    case CreateOutcome.Skipped: skippedCount++; break;
                                    case CreateOutcome.Failed: failedCount++; break;
                                }

                                index++;
                            }
                        }
                        else
                        {
                            var sku = $"New-{category}-{brand}-{productCode}-{index:D3}";
                            var product = BuildBaseProduct(sku, price, productCode, selectedWarrantyId, null);

                            var outcome = await CreateSingleAsync(productService, url, product, shopCode);
                            switch (outcome)
                            {
                                case CreateOutcome.Created: createdCount++; break;
                                case CreateOutcome.Skipped: skippedCount++; break;
                                case CreateOutcome.Failed: failedCount++; break;
                            }

                            index++;
                        }
                    }
                    else
                    {
                        var sku = $"New-{category}-{brand}-{productCode}-{index:D3}";
                        var product = BuildBaseProduct(sku, price, productCode, selectedWarrantyId, null);

                        var outcome = await CreateSingleAsync(productService, url, product, shopCode);
                        switch (outcome)
                        {
                            case CreateOutcome.Created: createdCount++; break;
                            case CreateOutcome.Skipped: skippedCount++; break;
                            case CreateOutcome.Failed: failedCount++; break;
                        }

                        index++;
                    }
                }
                catch (Exception ex)
                {
                    var err = $"{GetAllErrorMessages(ex)}";
                    Console.WriteLine(err);
                    errorList.Add(err);
                    failedCount++;
                }

            endOfLoop:
                Console.WriteLine($"{indexLink} - Completed : {url}");
                indexLink++;
            }

            if (errorList.Count > 0)
            {
                try
                {
                    Directory.CreateDirectory(@"C:\Logs");
                    var fileName = $"{DateTime.Now:yyyyMMdd-HHmmss}-InsertProducts-Errors.txt";
                    File.WriteAllLines(@"C:\Logs\" + fileName, errorList);
                }
                catch { /* ignore */ }
            }

            Console.WriteLine($"Finished: created={createdCount}, skipped={skippedCount}, failed={failedCount}");
        }

        // ------------------------ HELPERS ------------------------
        private static string ParseSlugFromUrl(string url)
        {
            // Accept full URL or partial; return the final segment like "snp-1336942218"
            var trimmed = url.Trim();
            if (trimmed.StartsWith("http", StringComparison.OrdinalIgnoreCase))
            {
                try
                {
                    var u = new Uri(trimmed);
                    trimmed = u.AbsolutePath.Trim('/');
                }
                catch { /* keep raw */ }
            }

            var last = trimmed.Split('/', StringSplitOptions.RemoveEmptyEntries).Last();
            // strip query
            last = last.Split('?', StringSplitOptions.RemoveEmptyEntries).First();
            return last;
        }

        private static string? NormalizeWarrantyId(string? input)
        {
            if (string.IsNullOrWhiteSpace(input)) return null;
            var x = input.Trim();
            if (x.StartsWith("warranty-", StringComparison.OrdinalIgnoreCase))
                x = x.Substring("warranty-".Length);
            return string.IsNullOrWhiteSpace(x) ? null : x;
        }

        /// <summary>
        /// Resolve product_code for an exact product by matching slug/URL against SearchInfo results.
        /// If multiple results come back, pick the one whose slug/url contains the requested slug.
        /// </summary>
        private static async Task<(bool Success, string? ProductCode, string? MatchedSlug, string? Message)>
            ResolveProductCodeAsync(InformationService infoSvc, string token, string requestedSlug)
        {
            // Also try the numeric part as a fallback key
            var digits = new string(requestedSlug.Where(char.IsDigit).ToArray());

            // Call SearchInfo once with slug (preferred)
            var search = await infoSvc.SearchInfoAsync(token, requestedSlug);
            var candidates = new List<JObject>();

            if (search?.IsSuccess == true && search.Value?.Data != null)
            {
                foreach (var item in search.Value.Data)
                {
                    var jo = JObject.Parse(JsonConvert.SerializeObject(item));
                    candidates.Add(jo);
                }
            }

            // If few/none, try with digits
            if (candidates.Count == 0 && !string.IsNullOrWhiteSpace(digits))
            {
                var search2 = await infoSvc.SearchInfoAsync(token, digits);
                if (search2?.IsSuccess == true && search2.Value?.Data != null)
                {
                    foreach (var item in search2.Value.Data)
                    {
                        var jo = JObject.Parse(JsonConvert.SerializeObject(item));
                        candidates.Add(jo);
                    }
                }
            }

            if (candidates.Count == 0)
                return (false, null, null, "no search results");

            // Try to find exact/strong match by common fields
            foreach (var c in candidates)
            {
                var slug =
                    c["slug"]?.ToString() ??
                    c["Slug"]?.ToString() ??
                    c["product_slug"]?.ToString() ??
                    c["ProductSlug"]?.ToString() ??
                    c["url"]?.ToString() ??
                    c["Url"]?.ToString() ??
                    c["link"]?.ToString() ??
                    c["Link"]?.ToString();

                if (!string.IsNullOrWhiteSpace(slug) &&
                    slug.Contains(requestedSlug, StringComparison.OrdinalIgnoreCase))
                {
                    var pcode =
                        c["product_code"]?.ToString() ??
                        c["ProductCode"]?.ToString() ??
                        c["productId"]?.ToString() ?? // some APIs misuse naming
                        c["ProductId"]?.ToString();

                    if (string.IsNullOrWhiteSpace(pcode))
                        return (false, null, null, "matched slug but product_code missing");

                    return (true, pcode, slug, null);
                }
            }

            // Fallback: if only one, take it but log ambiguity; otherwise fail loudly
            if (candidates.Count == 1)
            {
                var c = candidates[0];
                var pcode =
                    c["product_code"]?.ToString() ??
                    c["ProductCode"]?.ToString() ??
                    c["productId"]?.ToString() ??
                    c["ProductId"]?.ToString();

                var slug =
                    c["slug"]?.ToString() ??
                    c["Slug"]?.ToString() ??
                    c["url"]?.ToString() ??
                    c["Url"]?.ToString();

                if (!string.IsNullOrWhiteSpace(pcode))
                    return (true, pcode, slug, "single candidate fallback");
            }

            // Ambiguous -> list options to log
            Console.WriteLine("[ERROR] Search returned multiple ambiguous items. Refusing to create wrong product.");
            int i = 1;
            foreach (var c in candidates)
            {
                var pcode =
                    c["product_code"]?.ToString() ??
                    c["ProductCode"]?.ToString() ??
                    c["productId"]?.ToString() ??
                    c["ProductId"]?.ToString();

                var slug =
                    c["slug"]?.ToString() ??
                    c["Slug"]?.ToString() ??
                    c["url"]?.ToString() ??
                    c["Url"]?.ToString() ??
                    c["link"]?.ToString() ??
                    c["Link"]?.ToString();

                Console.WriteLine($"  {i++}) slug/url='{slug}' product_code='{pcode}'");
            }

            return (false, null, null, "ambiguous search results");
        }

        private static Product BuildBaseProduct(string sku, long price, string productCode, string? selectedWarrantyId, List<string>? _)
        {
            var product = new Product
            {
                LeadTime = 1,
                PackagingHeight = 30,
                PackagingLength = 30,
                PackagingWeight = 300,
                PackagingWidth = 30,
                HasExpressDelivery = true,
                Stock = 1,
                Capacity = 1,
                Sku = sku,
                Variations = new List<Product_Variation>(),
                Price = price,
                ProductId = productCode,
                WarrantyId = selectedWarrantyId
            };
            return product;
        }

        private static async Task<CreateOutcome> CreateSingleAsync(
            SnappShopAdmin.Services.ProductService productService,
            string url,
            Product product,
            string shopCode)
        {
            var insert = await productService.ProductInsertAsync(_token, shopCode, product);

            if (insert != null && insert.IsSuccess && insert.Value != null)
            {
                var invId = insert.Value.InventoryProductId;
                if (string.IsNullOrWhiteSpace(invId))
                {
                    Console.WriteLine($"[FAIL] Insert returned empty InventoryProductId for {url}");
                    return CreateOutcome.Failed;
                }
                else
                {
                    await Task.Delay(300);
                    var ret = await productService.ProductChangeStatusAsync(_token, Status.InActive, shopCode, invId);
                    Console.WriteLine($"[OK] Created link={url} id={invId} inactive={ret.IsSuccess}");

                    // optional DB write
                    if (!(_dbReadinessMessage?.StartsWith("[DB] OK") ?? false))
                        Console.WriteLine("[INFO] DB not ready; skipping DB save.");
                    else
                        await SaveSnappShopProductToDB(url, _token, shopCode, invId);

                    return CreateOutcome.Created;
                }
            }
            else if (insert != null && insert.IsSuccess && insert.Value == null)
            {
                Console.WriteLine($"[SKIP] Already exists for sku={product.Sku}");
                return CreateOutcome.Skipped;
            }
            else
            {
                var errMsg = (insert?.Errors?.Any() == true)
                    ? string.Join(" | ", insert!.Errors)
                    : "Unknown error";
                Console.WriteLine($"[FAIL] Create failed for {url} :: {errMsg}");
                return CreateOutcome.Failed;
            }
        }

        // ------------------------ OTHER OPS ------------------------
        private static async Task DisableAllAsync(Status status)
        {
            var productListData = new List<ProductList_Data>();
            var productService = GetService<SnappShopAdmin.Services.ProductService>();
            var shopCode = ResolveShopCode();

            var categories = new Dictionary<string, string>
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
                var pList = await productService.ProductListAsync(_token, shopCode, 1, categoryId: categoryId);
                if (pList.IsSuccess && pList.Value.Data != null)
                {
                    productListData = productListData.Concat(pList.Value.Data!).ToList();
                    if (pList.Value.Meta.Pagination.TotalPages > 1)
                    {
                        for (int i = 2; i <= pList.Value.Meta.Pagination.TotalPages; i++)
                        {
                            pList = await productService.ProductListAsync(_token, shopCode, i, categoryId: categoryId);
                            if (pList.IsSuccess && pList.Value.Data != null)
                                productListData = productListData.Concat(pList.Value.Data!).ToList();
                        }
                    }
                }
                else
                {
                    var msg = "ProductList not found!!!";
                    foreach (var err in pList.Errors) msg += ", " + err;
                    Console.WriteLine(msg);
                }
            }

            List<string> productIdList;
            if (status == Status.Active)
                productIdList = productListData.Where(p => !p.Active).Select(p => p.Id).Distinct().ToList();
            else
                productIdList = productListData.Where(p => p.Active).Select(p => p.Id).Distinct().ToList();

            Console.WriteLine($"All Products: {productIdList.Count}");
            var idx = 1;
            foreach (var productId in productIdList)
            {
                var result = await productService.ProductChangeStatusAsync(_token, status, shopCode, productId);
                if (result.IsSuccess)
                    Console.WriteLine($"{idx} - {productId} -> {status} -> OK");
                else
                    Console.WriteLine($"{idx} - {productId} -> {status} -> Error: {GetAllResultErrorMessages(result.Errors)}");
                idx++;
            }

            Console.WriteLine(productIdList.Count + " Done!");
            Console.WriteLine();
        }

        private static string BuildDatabaseReadinessMessage(IConfiguration configuration)
        {
            var connectionString = configuration.GetConnectionString("LocalDb");
            if (string.IsNullOrWhiteSpace(connectionString))
                return "[DB] SKIPPED (no LocalDb connection string configured).";

            try
            {
                var builder = new SqlConnectionStringBuilder(connectionString) { ConnectTimeout = 3 };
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
            var parts = new List<string>();
            foreach (var err in errorLst)
            {
                var s = (err ?? "").Trim();
                if (!s.IsNullOrEmpty()) parts.Add(s);
            }
            return parts.Count == 0 ? "Error" : "Error: " + string.Join(" | ", parts);
        }

        private static async Task<List<string>> InsertGroup(string url)
        {
            Console.WriteLine("Start Get Link");

            var pageType = "category";
            var brand = "";
            var category = "";

            var urlInfo = url.Replace("https://snappshop.ir/category/", "").Split('/');
            category = urlInfo[0];
            if (urlInfo.Length == 2)
            {
                brand = urlInfo[1];
                pageType = "category_brand";
            }

            var linkList = new List<string>();
            var data = await GetLink(0, brand, category, pageType);
            if (data != null)
            {
                foreach (var item in data.Items) linkList.Add($"https://snappshop.ir{item.Href.Replace("?nip", "").Trim()}");
                var page = data.Pagination.TotalPages;
                Console.WriteLine("Total Page: " + page);
                Console.WriteLine("compeleted Page: 1");

                for (int i = 1; i < page; i++)
                {
                    await Task.Delay(500);
                    data = await GetLink(i, brand, category, pageType);
                    if (data != null)
                        foreach (var item in data.Items) linkList.Add($"https://snappshop.ir{item.Href.Replace("?nip", "").Trim()}");
                    Console.WriteLine("compeleted Page: " + (i + 1));
                }
            }

            Console.WriteLine("End Get Link");
            return linkList;
        }

        private static async Task<SnappShopData?> GetLink(int skip, string brand, string category, string pageType)
        {
            SnappShopData? data = null;

            var baseUrl = string.IsNullOrWhiteSpace(_snappShopOptions.BaseUrl)
                ? "https://apix.snappshop.ir"
                : _snappShopOptions.BaseUrl.TrimEnd('/');
            var link = $"{baseUrl}/landing/v2?lat=35.7029792&lng=51.4285116";

            using var client = new HttpClient();
            var request = new HttpRequestMessage(HttpMethod.Post, link);

            var model = new Dictionary<string, object>
            {
                { "skip", skip },
                { "is_available", true },
                { "slug", category },
                { "render", 3 },
                { "page_type", pageType }
            };
            if (!brand.IsNullOrEmpty()) model["slug_2"] = brand;

            var json = JsonConvert.SerializeObject(model);
            request.Content = new StringContent(json, null, "application/json");

            var response = await client.SendAsync(request);
            var jsonContent = await response.Content.ReadAsStringAsync();

            var root = JObject.Parse(jsonContent);
            var structureArray = (JArray)root["data"]!["structure"]!;
            var filteredSections = structureArray
                .Where(section => section["section_type"]?.ToString() == "plp")
                .Select(section => new { Pagination = section["pagination"], Items = section["items"] })
                .ToList();

            var resultJson = JsonConvert.SerializeObject(filteredSections, Formatting.Indented);
            var dataList = JsonConvert.DeserializeObject<List<SnappShopData>>(resultJson);
            data = dataList!.FirstOrDefault();
            return data;
        }

        private static string GetAllErrorMessages(Exception ex)
        {
            var msg = ex.Message;
            if (ex.InnerException != null && !string.IsNullOrEmpty(ex.InnerException.Message))
                msg += $", Inner: {ex.InnerException.Message}";
            return msg;
        }

        private static string? RequestSingleWarrantyIdFromUser()
        {
            Console.WriteLine();
            Console.Write("Enter a warranty_id (single, optional). Leave empty to auto-select: ");
            var input = Console.ReadLine();
            return NormalizeWarrantyId(input);
        }

        private static async Task SaveSnappShopProductToDB(string url, string token, string shopCode, string productId)
        {
            var connectionString = _configuration.GetConnectionString("LocalDb");
            if (string.IsNullOrWhiteSpace(connectionString))
                connectionString = "Server=.;User ID=sa;Password=A1234a1@1;Database=VWareDB;MultipleActiveResultSets=true;TrustServerCertificate=True;";

            await using var dbContext = new ApplicationDbContext(connectionString!);

            try
            {
                var productService = GetService<SnappShopAdmin.Services.ProductService>();
                var productInfo = await productService.ProductInfoAsync(token, shopCode, productId);
                if (productInfo.IsSuccess && productInfo.Value != null)
                {
                    var product = productInfo.Value.Data;
                    var snp = new Domains.SnappShopProduct
                    {
                        UniqId = product.Id,
                        Title = product.Title,
                        TitleEn = product.TitleEn,
                        ProductId = product.ProductId,
                        ProductNumber = product.ProductNumber,
                        ParentProductId = product.ParentProductId,
                        Sku = product.Sku,
                        Link = $"https://snappshop.ir{product.Url}",
                        CategoryId = product.Category?.Id ?? "",
                        CategoryTitle = product.Category?.Title ?? "",
                        WarrantyId = product.Warranty?.Id,
                        WarrantyTitle = product.Warranty?.Title,
                        Color = product.VariationAttributes?.FirstOrDefault(c => c.Attribute?.SwatchType == "color")?.Value?.Title,
                        IsActive = true
                    };
                    dbContext.SnappShopProducts.Add(snp);
                    await dbContext.SaveChangesAsync();
                }
                else
                {
                    var err = $"Error in {url} : {GetAllResultErrorMessages(productInfo.Errors)}";
                    Console.WriteLine(err);
                }
            }
            catch (Exception ex)
            {
                var err = $"Error in {url} : {GetAllErrorMessages(ex)}";
                Console.WriteLine(err);
            }
        }
    }
}
