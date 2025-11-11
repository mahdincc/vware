using System;
using GiliX.Common;
using Microsoft.Extensions.Options;
using Newtonsoft.Json;
using SnappShopAdmin.Base;
using SnappShopAdmin.Models;
using SnappShopAdmin.Options;

namespace SnappShopAdmin.Services;

public class LoginService : SnappShopServiceBase
{
    public LoginService()
    {
    }

    public LoginService(IOptions<SnappShopOptions> options)
        : base(options)
    {
    }

    public LoginService(SnappShopOptions options)
        : base(options)
    {
    }

    public async Task<Result<bool>> PreLoginAsync(string phoneNumber)
    {
        var result = new FluentResults.Result<bool>();
        string apiUrl = BuildUrl("auth/v1/pre-login");
        using var client = new HttpClient();

        try
        {
            PreLoginModel model = new PreLoginModel
            {
                Mobile = phoneNumber,
            };
            string json = JsonConvert.SerializeObject(model);

            var request = new HttpRequestMessage(HttpMethod.Post, apiUrl);
            var content = new StringContent(json, null, "application/json");
            request.Content = content;
            var response = await client.SendAsync(request);
            //response.EnsureSuccessStatusCode();
            var responseBody = await response.Content.ReadAsStringAsync();
            switch (response.StatusCode)
            {
                case System.Net.HttpStatusCode.OK:
                    var successData = JsonConvert.DeserializeObject<ApiSuccessResponse<object>>(responseBody);
                    result.WithValue(value: successData!.Status);
                    result.WithSuccess("Done!");
                    break;
                case System.Net.HttpStatusCode.NotFound:
                case System.Net.HttpStatusCode.BadRequest:
                case System.Net.HttpStatusCode.UnprocessableContent:
                    var errorData = JsonConvert.DeserializeObject<ApiErrorResponse>(responseBody);
                    List<string> errors = errorData!.Errors
                                          .SelectMany(err => err.ErrorMessages)
                                          .ToList();
                    errors.Insert(0, errorData.Message);
                    result.WithErrors(errors);
                    break;
                case System.Net.HttpStatusCode.Forbidden:
                default:
                    result.WithErrors(new List<string> { "Problem or Forbidden!" });
                    Serilog.Log.Error($"{GetThis()}: {responseBody}");
                    break;
            }
        }
        catch (HttpRequestException ex)
        {
            var msg = ex.Message;
            if (ex.InnerException != null && !string.IsNullOrEmpty(ex.InnerException.Message))
            {
                msg += $", Inner: {ex.InnerException.Message}";
            }
            Serilog.Log.Error($"{GetThis()}: {msg}");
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
            Serilog.Log.Error($"{GetThis()}: {msg}");
            //
            result.WithError(errorMessage: msg);
        }
        return result.ConvertToDtxResult();
    }

    public async Task<Result<OtpLoginDataModel>> OtpLoginAsync(string phoneNumber, string code)
    {
        var result = new FluentResults.Result<OtpLoginDataModel>();
        string apiUrl = BuildUrl("auth/v1/otp-login");
        using var client = new HttpClient();

        try
        {
            OtpLoginModel model = new OtpLoginModel
            {
                Mobile = phoneNumber,
                Code = code
            };
            string json = JsonConvert.SerializeObject(model);
            var request = new HttpRequestMessage(HttpMethod.Post, apiUrl);
            
            request.Headers.Add("x-client-type", "seller");
            //request.Headers.Add("sec-ch-ua", "Not(A:Brand\";v=\"99\", \"Google Chrome\";v=\"133\", \"Chromium\";v=\"133");
            //request.Headers.Add("sec-ch-ua-platform", "Windows");
            //request.Headers.Add("sec-fetch-dest", "empty");
            //request.Headers.Add("sec-fetch-mode", "cors");
            //request.Headers.Add("sec-fetch-site", "same-site");
            request.Headers.Add("User-Agent", "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/133.0.0.0 Safari/537.36");
            request.Headers.Add("referer", "https://seller.snappshop.ir/");
            request.Headers.Add("origin", "https://seller.snappshop.ir");
            //request.Headers.Add("snappshop-seller-code", GetVendorId());

            var content = new StringContent(json, null, "application/json");
            request.Content = content;
            var response = await client.SendAsync(request);
            //response.EnsureSuccessStatusCode();
            var responseBody = await response.Content.ReadAsStringAsync();
            switch (response.StatusCode)
            {
                case System.Net.HttpStatusCode.OK:
                    var successData = JsonConvert.DeserializeObject<ApiSuccessResponse<OtpLoginDataModel>>(responseBody);
                    result.WithValue(value: successData!.Data!);
                    result.WithSuccess("Done!");
                    break;
                case System.Net.HttpStatusCode.NotFound:
                case System.Net.HttpStatusCode.BadRequest:
                case System.Net.HttpStatusCode.UnprocessableContent:
                    var errorData = JsonConvert.DeserializeObject<ApiErrorResponse>(responseBody);
                    List<string> errors = errorData!.Errors
                                          .SelectMany(err => err.ErrorMessages)
                                          .ToList();
                    errors.Insert(0, errorData.Message);
                    result.WithErrors(errors);
                    break;
                case System.Net.HttpStatusCode.Forbidden:
                default:
                    result.WithErrors(new List<string> { "Problem or Forbidden!" });
                    Serilog.Log.Error($"{GetThis()}: {responseBody}");
                    break;
            }
        }
        catch (HttpRequestException ex)
        {
            var msg = ex.Message;
            if (ex.InnerException != null && !string.IsNullOrEmpty(ex.InnerException.Message))
            {
                msg += $", Inner: {ex.InnerException.Message}";
            }
            Serilog.Log.Error($"{GetThis()}: {msg}");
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
            Serilog.Log.Error($"{GetThis()}: {msg}");
            //
            result.WithError(errorMessage: msg);
        }
        return result.ConvertToDtxResult();
    }
}
