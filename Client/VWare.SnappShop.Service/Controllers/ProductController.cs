using Serilog;
using SnappShopAdmin.Services;
using GiliX.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SnappShopAdmin.Models;
using SnappShopAdmin.Enums;
using VWare.SnappShop.Service.Models;

namespace VWare.SnappShop.Service.Controllers
{
    public class ProductController : Infrastructure.ApiControllerBase
    {
        #region Fields
        private readonly ProductService _productService;
        private static readonly Serilog.ILogger _logger = Log.ForContext<ProductController>();
        #endregion

        #region Constructor
        public ProductController(ProductService productService) : base()
        {
            _productService = productService;
        }
        #endregion

        #region Methods
        [AllowAnonymous]
        [HttpPost("list")]
        [ProducesResponseType(type: typeof(Result<ProductListModel>), statusCode: StatusCodes.Status200OK)]
        [ProducesResponseType(type: typeof(Result), statusCode: StatusCodes.Status400BadRequest)]
        public async Task<Result<ProductListModel>> ProductListAsync([FromBody] FromBody_ProductList model)
        {
            var result = new FluentResults.Result<ProductListModel>();

            try
            {
                var data = await _productService.ProductListAsync(model.token, model.shopCode, model.page, model.activeStatus, model.categoryId);
                if (data.IsSuccess)
                {
                    result.WithSuccess(successMessage: "done");
                    result.WithValue(value: data.Value);
                }
                else
                {
                    result.WithErrors(data.Errors);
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

            return result.ConvertToDtxResult();
        }

        [AllowAnonymous]
        [HttpPost("change-status")]
        [ProducesResponseType(type: typeof(Result<bool>), statusCode: StatusCodes.Status200OK)]
        [ProducesResponseType(type: typeof(Result), statusCode: StatusCodes.Status400BadRequest)]
        public async Task<Result<bool>> ProductChangeStatusAsync([FromBody] FromBody_ProductChangeStatus model)
        {
            var result = new FluentResults.Result<bool>();

            try
            {
                var data = await _productService.ProductChangeStatusAsync(model.token, model.status, model.shopCode, model.productId);
                if (data.IsSuccess)
                {
                    result.WithSuccess(successMessage: "done");
                    result.WithValue(value: data.Value);
                }
                else
                {
                    result.WithErrors(data.Errors);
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

            return result.ConvertToDtxResult();
        }

        [AllowAnonymous]
        [HttpPost("insert")]
        [ProducesResponseType(type: typeof(Result<ProductResponseModel>), statusCode: StatusCodes.Status200OK)]
        [ProducesResponseType(type: typeof(Result), statusCode: StatusCodes.Status400BadRequest)]
        public async Task<Result<ProductResponseModel>> ProductInsertAsync([FromBody] FromBody_ProductInsert model)
        {
            var result = new FluentResults.Result<ProductResponseModel>();

            try
            {
                var data = await _productService.ProductInsertAsync(model.token, model.shopCode, model.product);
                if (data.IsSuccess)
                {
                    result.WithSuccess(successMessage: "done");
                    result.WithValue(value: data.Value);
                }
                else
                {
                    result.WithErrors(data.Errors);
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

            return result.ConvertToDtxResult();
        }

        [AllowAnonymous]
        [HttpPost("update")]
        [ProducesResponseType(type: typeof(Result<bool>), statusCode: StatusCodes.Status200OK)]
        [ProducesResponseType(type: typeof(Result), statusCode: StatusCodes.Status400BadRequest)]
        public async Task<Result<bool>> ProductUpdateAsync([FromBody] FromBody_ProductUpdate model)
        {
            var result = new FluentResults.Result<bool>();

            try
            {
                var data = await _productService.ProductUpdateAsync(model.token, model.shopCode, model.productId, model.product);
                if (data.IsSuccess)
                {
                    result.WithSuccess(successMessage: "done");
                    result.WithValue(value: data.Value);
                }
                else
                {
                    result.WithErrors(data.Errors);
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

            return result.ConvertToDtxResult();
        }

        [AllowAnonymous]
        [HttpPost("get-info")]
        [ProducesResponseType(type: typeof(Result<bool>), statusCode: StatusCodes.Status200OK)]
        [ProducesResponseType(type: typeof(Result), statusCode: StatusCodes.Status400BadRequest)]
        public async Task<Result<bool>> ProductGetInformationAsync([FromBody] FromBody_ProductUpdate model)
        {
            var result = new FluentResults.Result<bool>();

            try
            {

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

            return result.ConvertToDtxResult();
        }
        #endregion
    }
}
