using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SnappShopAdmin.Services;
using GiliX.Common;
using SnappShopAdmin.Models;
using VWare.SnappShop.Service.Models;
using Serilog;

namespace VWare.SnappShop.Service.Controllers
{
    public class InformationController : Infrastructure.ApiControllerBase
    {
        #region Fields
        private readonly InformationService _informationService;
        private static readonly Serilog.ILogger _logger = Log.ForContext<InformationController>();
        #endregion

        #region Constructor
        public InformationController(InformationService informationService) : base()
        {
            _informationService = informationService;
        }
        #endregion

        #region Methods
        [AllowAnonymous]
        [HttpPost("all-info")]
        [ProducesResponseType(type: typeof(Result<InformationModel>), statusCode: StatusCodes.Status200OK)]
        [ProducesResponseType(type: typeof(Result), statusCode: StatusCodes.Status400BadRequest)]
        public async Task<Result<InformationModel>> AllInfoAsync([FromBody] FromBody_AllInfo model)
        {
            var result = new FluentResults.Result<InformationModel>();

            try
            {
                var data = await _informationService.AllInfoAsync(model.token, model.productCode);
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
        [HttpPost("search-info")]
        [ProducesResponseType(type: typeof(Result<SearchInformationModel>), statusCode: StatusCodes.Status200OK)]
        [ProducesResponseType(type: typeof(Result), statusCode: StatusCodes.Status400BadRequest)]
        public async Task<Result<SearchInformationModel>> SearchInfoAsync([FromBody] FromBody_SearchInfo model)
        {
            var result = new FluentResults.Result<SearchInformationModel>();

            try
            {
                var data = await _informationService.SearchInfoAsync(model.token, model.productId);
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
        [HttpPost("get-categories")]
        [ProducesResponseType(type: typeof(Result<CategoryModel>), statusCode: StatusCodes.Status200OK)]
        [ProducesResponseType(type: typeof(Result), statusCode: StatusCodes.Status400BadRequest)]
        public async Task<Result<CategoryModel>> GetCategoriesAsync([FromBody] FromBody_GetCategories model)
        {
            var result = new FluentResults.Result<CategoryModel>();

            try
            {
                var data = await _informationService.GetCategoriesAsync(model.token, model.shopCode);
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
        #endregion
    }
}
