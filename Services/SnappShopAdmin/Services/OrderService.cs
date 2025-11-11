using System;
using System.Collections.Generic;
using GiliX.Common;
using Microsoft.Extensions.Options;
using Newtonsoft.Json;
using SnappShopAdmin.Base;
using SnappShopAdmin.Models;
using SnappShopAdmin.Options;

namespace SnappShopAdmin.Services;

public class OrderService : SnappShopServiceBase
{
    public OrderService()
    {
    }

    public OrderService(IOptions<SnappShopOptions> options)
        : base(options)
    {
    }

    public OrderService(SnappShopOptions options)
        : base(options)
    {
    }

    public async Task<Result<OrderListModel>> OrderListAsync(string token, string shopCode, int page, string startDate = "2025-01-01", string endDate = "2025-12-31")
    {
        var result = new FluentResults.Result<OrderListModel>();
        var vendorId = GetVendorId(shopCode);
        string apiUrl = BuildUrl($"vendors/v1/{vendorId}/orders/report?start_date={startDate}&end_date={endDate}&page={page}");
        using var client = new HttpClient();
        try
        {
            var request = new HttpRequestMessage(HttpMethod.Get, apiUrl);
            request.Headers.Add("Authorization", "Bearer " + token);

            request.Headers.Add("x-client-type", "seller");
            request.Headers.Add("User-Agent", "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/133.0.0.0 Safari/537.36");
            request.Headers.Add("referer", "https://seller.snappshop.ir/");
            request.Headers.Add("origin", "https://seller.snappshop.ir");
            request.Headers.Add("x-origin", "https://seller.snappshop.ir");
            request.Headers.Add("priority", "u=1, i");
            request.Headers.Add("snappshop-seller-code", vendorId);

            //client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
            var response = await client.SendAsync(request);
            //response.EnsureSuccessStatusCode();
            var responseBody = await response.Content.ReadAsStringAsync();
            switch (response.StatusCode)
            {
                case System.Net.HttpStatusCode.OK:
                    var successData = JsonConvert.DeserializeObject<OrderListModel>(responseBody);
                    result.WithValue(successData!);
                    result.WithSuccess("Done!");
                    break;
                case System.Net.HttpStatusCode.NotFound:
                case System.Net.HttpStatusCode.BadRequest:
                case System.Net.HttpStatusCode.UnprocessableContent:
                case System.Net.HttpStatusCode.Unauthorized:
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

