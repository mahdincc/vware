using System;
using System.Collections.Generic;
using System.Linq;
using GiliX.Common;
using Microsoft.Extensions.Options;
using Newtonsoft.Json;
using SnappShopAdmin.Base;
using SnappShopAdmin.Models;
using SnappShopAdmin.Options;

namespace SnappShopAdmin.Services;

public class InformationService : SnappShopServiceBase
{
    public InformationService()
    {
    }

    public InformationService(IOptions<SnappShopOptions> options)
        : base(options)
    {
    }

    public InformationService(SnappShopOptions options)
        : base(options)
    {
    }

    /// <summary>
    /// Include Color list and Warranty List
    /// </summary>
    /// <param name="token"></param>
    /// <param name="productCode"></param>
    /// <returns>All warranty and color list</returns>
    public async Task<Result<InformationModel>> AllInfoAsync(string token, string productCode)
    {
        var result = new FluentResults.Result<InformationModel>();
        string apiUrl = BuildUrl($"products/v1/inventory-management/products/{productCode}");
        using var client = new HttpClient();
        var vendorId = GetVendorId();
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
                    var successData = JsonConvert.DeserializeObject<InformationModel>(responseBody);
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
            var msg = $"ProductCode: {productCode} - {ex.Message}";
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
            var msg = $"ProductCode: {productCode} - {ex.Message}";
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

    /// <summary>
    /// For Find Product Code from the product Id in the URL
    /// </summary>
    /// <param name="token"></param>
    /// <param name="productId"></param>
    /// <returns></returns>
    public async Task<Result<SearchInformationModel>> SearchInfoAsync(string token, string productId)
    {
        var result = new FluentResults.Result<SearchInformationModel>();
        string apiUrl = BuildUrl($"products/v1/inventory-management/products?query={productId}&page=1");
        using var client = new HttpClient();
        var vendorId = GetVendorId();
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
                    var successData = JsonConvert.DeserializeObject<SearchInformationModel>(responseBody);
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
            var msg = $"ProductId: {productId} - {ex.Message}";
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
            var msg = $"ProductId: {productId} - {ex.Message}";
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

    /// <summary>
    /// List Of all Category
    /// </summary>
    /// <param name="token"></param>
    /// <param name="shopCode"></param>
    /// <returns></returns>
    public async Task<Result<CategoryModel>> GetCategoriesAsync(string token, string shopCode)
    {
        var result = new FluentResults.Result<CategoryModel>();
        var vendorId = GetVendorId(shopCode);
        string apiUrl = BuildUrl($"vendors/v1/{vendorId}/inventory/categories");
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
                    var successData = JsonConvert.DeserializeObject<CategoryModel>(responseBody);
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
