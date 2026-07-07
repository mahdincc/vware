using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SnappShopAdmin.Models;
using SnappShopAdmin.Services;
using GiliX.Common;
using VWare.SnappShop.Service.Models;
using Serilog;

namespace VWare.SnappShop.Service.Controllers
{
    public class LoginController : Infrastructure.ApiControllerBase
    {
        #region Fields
        private readonly LoginService _loginService;
        private static readonly Serilog.ILogger _logger = Log.ForContext<LoginController>();
        #endregion

        #region Constructor
        public LoginController(LoginService loginService) : base()
        {
            _loginService = loginService;
        }
        #endregion

        #region Methods
        [AllowAnonymous]
        [HttpPost("pre-login")]
        [ProducesResponseType(type: typeof(Result<bool>), statusCode: StatusCodes.Status200OK)]
        [ProducesResponseType(type: typeof(Result), statusCode: StatusCodes.Status400BadRequest)]
        public async Task<Result<bool>> PreLoginAsync([FromBody] FromBody_PreLogin model)
        {
            var result = new FluentResults.Result<bool>();

            try
            {
                var data = await _loginService.PreLoginAsync(model.phoneNumber);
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
        [HttpPost("otp-login")]
        [ProducesResponseType(type: typeof(Result<OtpLoginDataModel>), statusCode: StatusCodes.Status200OK)]
        [ProducesResponseType(type: typeof(Result), statusCode: StatusCodes.Status400BadRequest)]
        public async Task<Result<OtpLoginDataModel>> OtpLoginAsync([FromBody] FromBody_OtpLogin model)
        {
            var result = new FluentResults.Result<OtpLoginDataModel>();

            try
            {
                var data = await _loginService.OtpLoginAsync(model.phoneNumber, model.code);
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
