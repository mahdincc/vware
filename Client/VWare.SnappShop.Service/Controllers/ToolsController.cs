using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using GiliX.Common;
using Serilog;
using Microsoft.Extensions.Options;
using VWare.SnappShop.Service.Models;
using VWare.SnappShop.Service.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Domains;
using System;
using SnappShopAdmin.Models;
using static System.Net.Mime.MediaTypeNames;

namespace VWare.SnappShop.Service.Controllers
{
    public class ToolsController : Infrastructure.ApiControllerBase
    {
        #region Fields
        private readonly DbService _dbService;
        private static readonly Serilog.ILogger _logger = Log.ForContext<ToolsController>();
        private readonly IOptionsMonitor<SettingsModel> _settingsMonitor;
        private SettingsModel _settings
        {
            get
            {
                return _settingsMonitor.CurrentValue;
            }
            set;
        }
        #endregion

        #region Constructor
        public ToolsController(IOptionsMonitor<SettingsModel> settingsMonitor, DbService dbService) : base()
        {
            _settingsMonitor = settingsMonitor;
            _dbService = dbService;
        }
        #endregion

        #region Methods
        [AllowAnonymous]
        [HttpGet("get-last-crawler")]
        [ProducesResponseType(type: typeof(Result), statusCode: StatusCodes.Status200OK)]
        [ProducesResponseType(type: typeof(Result), statusCode: StatusCodes.Status400BadRequest)]
        public async Task<Result<string>> GetLastCrawlerDataAsync()
        {
            var result = new FluentResults.Result<string>();

            if (_settings == null)
            {
                _logger.Error($"{GetThis()}: Settings not found!");
                result.WithError(errorMessage: $"{GetThis()}: Settings not found!");
                return result.ConvertToDtxResult();
            }

            var dbContext = _dbService.DbContext();
            try
            {
                var lastCrawler = await dbContext.Crawlers.FirstOrDefaultAsync(u => u.IsActive);
                if (lastCrawler != null)
                {
                    string text = "Last Crawler\n\n" +
                                  $"ID: {lastCrawler.Id.ToString()}\n" +
                                  $"Date: {lastCrawler.InsertDateTime.ToString("yyyy-MM-dd HH:mm:ss")} ({lastCrawler.Title})";

                    result.WithSuccess(successMessage: "done");
                    result.WithValue(value: text);
                }
                else
                {
                    result.WithError("Error finding last crawler!");
                }
            }
            catch (Exception ex)
            {
                result.WithError(errorMessage: ex.Message);
                if (ex.InnerException != null && !string.IsNullOrEmpty(ex.InnerException.Message))
                {
                    result.WithError(ex.InnerException.Message);
                }

                _logger.Error($"{GetThis()}: {GetAllErrorMessages(ex)}");
            }
            finally
            {
                dbContext.Dispose();
            }

            return result.ConvertToDtxResult();
        }

        [AllowAnonymous]
        [HttpPost("get-product-info")]
        [ProducesResponseType(type: typeof(Result), statusCode: StatusCodes.Status200OK)]
        [ProducesResponseType(type: typeof(Result), statusCode: StatusCodes.Status400BadRequest)]
        public async Task<Result<string>> GetProductInformationAsync([FromBody] FromBody_ProductInfo model)
        {
            var result = new FluentResults.Result<string>();

            var dbContext = _dbService.DbContext();
            try
            {
                var productsPriceUpdate = await dbContext.ProductsPriceUpdate
                    .FirstOrDefaultAsync(
                        ppu =>ppu.Id.ToString() == model.productCode
                    );
                if (productsPriceUpdate != null)
                {
                    var product = productsPriceUpdate.Product;
                    var priceUpdate = productsPriceUpdate.PriceUpdate;
                    
                    if (product != null && priceUpdate != null) 
                    {
                        var crawler = priceUpdate.Crawler;
                        if (crawler != null)
                        {
                            long price = product.PriceWithDiscount > 0 ? product.PriceWithDiscount : product.Price;
                            string text = 
                                        "Product Info\n" +
                                        $"ID: {productsPriceUpdate.Id.ToString()}\n" +
                                        $"Product Code: {productsPriceUpdate.ProductCode}\n" +
                                        $"Product Number: {productsPriceUpdate.ProductNumber}\n" +
                                        $"Name: {product.Name}\n" +
                                        $"Color: {product.Color}\n" +
                                        $"Link: {productsPriceUpdate.Link}\n\n" +
                                        "Price Info\n" +
                                        $"Price in Shop: {price.ToString("N0")} {product.PriceUnit}\n" +
                                        $"Price in SnappShop (Our Price): {productsPriceUpdate.Price.ToString("N0")} {product.PriceUnit}\n\n" +
                                        "Calculator Info:\n" +
                                        $"Delivery Cost: {priceUpdate.DeliveryCost.ToString("N0")}\n" +
                                        $"Commission: {priceUpdate.Commission}\n" +
                                        $"Minimum Profit Percentage: {priceUpdate.MinimumProfitPercentage}\n\n" +
                                        "Crawler Info\n" +
                                        $"Date: {crawler.InsertDateTime.ToString("yyyy-MM-dd HH:mm:ss")} ({crawler.Title})"
                                        ;
                            result.WithSuccess(successMessage: "done");
                            result.WithValue(value: text);
                        }
                        else
                        {
                            result.WithError("Error finding product!");
                        }
                    }
                    else
                    {
                        result.WithError("Error finding product!");
                    }
                }
                else
                {
                    result.WithError("Error finding product!");
                }
            }
            catch (Exception ex)
            {
                result.WithError(errorMessage: ex.Message);
                if (ex.InnerException != null && !string.IsNullOrEmpty(ex.InnerException.Message))
                {
                    result.WithError(ex.InnerException.Message);
                }

                _logger.Error($"{GetThis()}: {GetAllErrorMessages(ex)}");
            }
            finally
            {
                dbContext.Dispose();
            }

            return result.ConvertToDtxResult();
        }

        [AllowAnonymous]
        [HttpPost("change-all-product-stock")]
        [ProducesResponseType(type: typeof(Result), statusCode: StatusCodes.Status200OK)]
        [ProducesResponseType(type: typeof(Result), statusCode: StatusCodes.Status400BadRequest)]
        public async Task<Result<string>> ChangeAllProductStockAsync([FromBody] FromBody_ChangeAllProductStock model)
        {
            var result = new FluentResults.Result<string>();
            DateTime StartDate = DateTime.Now;
            var token = model.token;
            var shopCode = model.shopCode;
            var dbContext = _dbService.DbContext();
            try
            {
                var products = dbContext.SnappShopProducts.ToList();

                List<ProductAutomationChangeUpdate_Product> productUpdateList = new();
                ProductAutomationChangeUpdateModel updateList = new();
                foreach (var product in products)
                {
                    ProductAutomationChangeUpdate_Product updProduct = new()
                    {
                        Id = product.UniqId,
                        Stock = model.stock,
                        Price = 0
                    };
                    productUpdateList.Add(updProduct);
                }

                SnappShopAdmin.Services.Automation.ProductService productService = new();

                List<string> errList = new();
                int batchSize = 100;
                for (int index = 0; index < productUpdateList.Count; index += batchSize)
                {
                    var puList = productUpdateList.Skip(index).Take(batchSize).ToList();
                    updateList.Products = puList;
                    var updateResult = await productService.ProductChangeStockAsync(token, shopCode, updateList, model.userAgent);
                    if (updateResult != null)
                    {
                        if (updateResult.IsSuccess)
                        {
                            foreach (var product in updateResult.Value)
                            {
                                foreach (var msg in product.Messages)
                                {
                                    errList.Add(msg);
                                }
                            }
                        }
                        else
                        {
                            var msg = $"{GetThis()}: {GetAllResultErrorMessages(updateResult.Errors)}";
                            errList.Add(msg);
                        }
                    }
                    else
                    {
                        var msg = $"{GetThis()}: Error in ProductUpdateAsync!";
                        errList.Add(msg);
                    }
                }
                if (errList.Count > 0)
                {
                    var msg = $"{GetThis()}: {GetAllResultErrorMessages(errList)}";
                    _logger.Error(msg);
                    result.WithError(msg);
                }
                else
                {
                    DateTime EndDate = DateTime.Now;
                    var taskDuration = EndDate - StartDate;
                    var msg = $"Changed All Products Stock (set to: {model.stock.ToString()}) (Duration: {taskDuration}).";
                    result.WithSuccess(successMessage: "done");
                    result.WithValue(value: msg);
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
                result.WithError(msg);
            }
            finally
            {
                dbContext.Dispose();
            }

            return result.ConvertToDtxResult();
        }
        #endregion
    }
}
