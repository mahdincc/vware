using System;
using System.Collections.Generic;
using GiliX.Common;
using Microsoft.Extensions.Options;
using Newtonsoft.Json;
using SnappShopAdmin.Base;
using SnappShopAdmin.Models;
using SnappShopAdmin.Options;

namespace SnappShopAdmin.Services.Automation;

public class ProductService : SnappShopServiceBase
{
    public ProductService()
    {
    }

    public ProductService(IOptions<SnappShopOptions> options)
        : base(options)
    {
    }

    public ProductService(SnappShopOptions options)
        : base(options)
    {
    }

    public async Task<Result<ProductAutomationListModel>> ProductListAsync(string token, string shopCode, int page, bool? activeStatus = null, string? categoryId = null)
    {
        var result = new FluentResults.Result<ProductAutomationListModel>();
        string category = "";
        if (!categoryId.IsNullOrEmpty())
        {
            category = $"category_id={categoryId}&";
        }
        string active = "";
        if (activeStatus != null)
        {
            active = $"active={((activeStatus == true) ? "true" : "false")}&";
        }
        var vendorId = GetVendorId(shopCode);
        string apiUrl = BuildAutomationUrl($"vendors/{vendorId}/products?{category}{active}page={page}");
        using var client = new HttpClient();
        try
        {
            var request = new HttpRequestMessage(HttpMethod.Get, apiUrl);
            request.Headers.Add("Authorization", "Bearer " + token);
            // Add seller headers to avoid aggressive rate limiting
            request.Headers.Add("x-client-type", "seller");
            request.Headers.Add("snappshop-seller-code", vendorId);
            request.Headers.Add("referer", "https://seller.snappshop.ir/");
            request.Headers.Add("origin", "https://seller.snappshop.ir");
            var response = await client.SendAsync(request);
            //response.EnsureSuccessStatusCode();
            var responseBody = await response.Content.ReadAsStringAsync();
            switch (response.StatusCode)
            {
                case System.Net.HttpStatusCode.OK:
                    var successData = JsonConvert.DeserializeObject<ProductAutomationListModel>(responseBody);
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
                    Console.WriteLine($"[ProductService] Forbidden at page {page}: {responseBody}");
                    result.WithErrors(new List<string> { $"Forbidden (page={page}): {responseBody}" });
                    Serilog.Log.Error($"{GetThis()}: Forbidden response at page {page}: {responseBody}");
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

    public async Task<Result<List<ProductAutomationLUpdateResponseModel>>> ProductUpdateAsync(string token, string shopCode, ProductAutomationLUpdateModel products, string userAgent)
    {
        var result = new FluentResults.Result<List<ProductAutomationLUpdateResponseModel>>();
        var vendorId = GetVendorId(shopCode);
        string apiUrl = BuildAutomationUrl($"vendors/{vendorId}/products");
        using var client = new HttpClient();
        try
        {
            string json = JsonConvert.SerializeObject(products);
            var request = new HttpRequestMessage(HttpMethod.Patch, apiUrl);
            request.Headers.Add("Authorization", "Bearer " + token);
            var ua = string.IsNullOrWhiteSpace(GetUserAgent()) ? userAgent : GetUserAgent();
            if (string.IsNullOrWhiteSpace(ua))
            {
                ua = "REPLACE_WITH_UNIQUE_CODE";
            }
            request.Headers.Add("User-Agent", ua);

            var content = new StringContent(json, null, "application/json");
            request.Content = content;
            var response = await client.SendAsync(request);
            //response.EnsureSuccessStatusCode();
            var responseBody = await response.Content.ReadAsStringAsync();

            switch (response.StatusCode)
            {
                case System.Net.HttpStatusCode.OK:
                    var successData = JsonConvert.DeserializeObject<ApiSuccessResponse<List<ProductAutomationLUpdateResponseModel>>>(responseBody);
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
            var msg = $"{ex.Message}";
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
            var msg = $"{ex.Message}";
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
    /// Get product info from automation API. Returns product details by ID.
    /// </summary>
    public async Task<Result<ProductAutomationList_Data>> ProductInfoAsync(string token, string shopCode, string productId, string? userAgent = null)
    {
        var result = new FluentResults.Result<ProductAutomationList_Data>();
        var vendorId = GetVendorId(shopCode);
        string apiUrl = BuildAutomationUrl($"vendors/{vendorId}/products/{productId}");
        using var client = new HttpClient();
        try
        {
            var request = new HttpRequestMessage(HttpMethod.Get, apiUrl);
            request.Headers.Add("Authorization", "Bearer " + token);
            var ua = string.IsNullOrWhiteSpace(GetUserAgent()) ? userAgent : GetUserAgent();
            if (string.IsNullOrWhiteSpace(ua))
            {
                ua = "REPLACE_WITH_UNIQUE_CODE";
            }
            request.Headers.Add("User-Agent", ua);

            var response = await client.SendAsync(request);
            var responseBody = await response.Content.ReadAsStringAsync();

            switch (response.StatusCode)
            {
                case System.Net.HttpStatusCode.OK:
                    var successData = JsonConvert.DeserializeObject<ApiSuccessResponse<ProductAutomationList_Data>>(responseBody);
                    if (successData?.Data != null)
                    {
                        result.WithValue(successData.Data);
                        result.WithSuccess("Done!");
                    }
                    else
                    {
                        result.WithError("No data in response");
                    }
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
            var msg = $"{ex.Message}";
            if (ex.InnerException != null && !string.IsNullOrEmpty(ex.InnerException.Message))
            {
                msg += $", Inner: {ex.InnerException.Message}";
            }
            Serilog.Log.Error($"{GetThis()}: {msg}");
            result.WithError(errorMessage: msg);
        }
        catch (Exception ex)
        {
            var msg = $"{ex.Message}";
            if (ex.InnerException != null && !string.IsNullOrEmpty(ex.InnerException.Message))
            {
                msg += $", Inner: {ex.InnerException.Message}";
            }
            Serilog.Log.Error($"{GetThis()}: {msg}");
            result.WithError(errorMessage: msg);
        }
        return result.ConvertToDtxResult();
    }

    public async Task<Result<List<ProductAutomationLUpdateResponseModel>>> ProductChangeStockAsync(string token, string shopCode, ProductAutomationChangeUpdateModel products, string userAgent)
    {
        var result = new FluentResults.Result<List<ProductAutomationLUpdateResponseModel>>();
        var vendorId = GetVendorId(shopCode);
        string apiUrl = BuildAutomationUrl($"vendors/{vendorId}/products");
        using var client = new HttpClient();
        try
        {
            string json = JsonConvert.SerializeObject(products);
            var request = new HttpRequestMessage(HttpMethod.Patch, apiUrl);
            request.Headers.Add("Authorization", "Bearer " + token);
            var ua = string.IsNullOrWhiteSpace(GetUserAgent()) ? userAgent : GetUserAgent();
            if (string.IsNullOrWhiteSpace(ua))
            {
                ua = "REPLACE_WITH_UNIQUE_CODE";
            }
            request.Headers.Add("User-Agent", ua);

            var content = new StringContent(json, null, "application/json");
            request.Content = content;
            var response = await client.SendAsync(request);
            //response.EnsureSuccessStatusCode();
            var responseBody = await response.Content.ReadAsStringAsync();

            switch (response.StatusCode)
            {
                case System.Net.HttpStatusCode.OK:
                    var successData = JsonConvert.DeserializeObject<ApiSuccessResponse<List<ProductAutomationLUpdateResponseModel>>>(responseBody);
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
                case System.Net.HttpStatusCode.TooManyRequests:
                    result.WithErrors(new List<string> { $"RateLimit: {responseBody}" });
                    Serilog.Log.Warning($"{GetThis()}: Rate limited (429) - {responseBody}");
                    break;
                case System.Net.HttpStatusCode.Forbidden:
                default:
                    if (responseBody.Contains("211011"))
                    {
                        result.WithErrors(new List<string> { $"RateLimit: {responseBody}" });
                        Serilog.Log.Warning($"{GetThis()}: Rate limited (211011) - {responseBody}");
                    }
                    else
                    {
                        result.WithErrors(new List<string> { "Problem or Forbidden!" });
                        Serilog.Log.Error($"{GetThis()}: {responseBody}");
                    }
                    break;
            }
        }
        catch (HttpRequestException ex)
        {
            var msg = $"{ex.Message}";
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
            var msg = $"{ex.Message}";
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
