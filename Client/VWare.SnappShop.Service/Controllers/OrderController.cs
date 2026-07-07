using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Serilog;
using SnappShopAdmin.Models;
using SnappShopAdmin.Services;
using GiliX.Common;
using VWare.SnappShop.Service.Models;

namespace VWare.SnappShop.Service.Controllers
{
    public class OrderController : Infrastructure.ApiControllerBase
    {
        #region Fields
        private readonly OrderService _orderService;
        private static readonly Serilog.ILogger _logger = Log.ForContext<OrderController>();
        #endregion

        #region Constructor
        public OrderController(OrderService orderService) : base()
        {
            _orderService = orderService;
        }
        #endregion

        #region Methods
        [AllowAnonymous]
        [HttpPost("all-info")]
        [ProducesResponseType(type: typeof(Result<OrderListModel>), statusCode: StatusCodes.Status200OK)]
        [ProducesResponseType(type: typeof(Result), statusCode: StatusCodes.Status400BadRequest)]
        public async Task<Result<OrderListModel>> OrderListAsync([FromBody] FromBody_OrderList model)
        {
            var result = new FluentResults.Result<OrderListModel>();

            try
            {
                var data = await _orderService.OrderListAsync(model.token, model.shopCode, model.page, model.startDate, model.endDate);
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
