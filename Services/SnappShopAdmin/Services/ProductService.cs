using GiliX.Common;
using Newtonsoft.Json;
using SnappShopAdmin.Base;
using SnappShopAdmin.Enums;
using SnappShopAdmin.Models;
using System;

namespace SnappShopAdmin.Services;

public class ProductService : BaseClass
{
    public async Task<Result<ProductListModel>> ProductListAsync(string token, string shopCode, int page, bool? activeStatus = null, string? categoryId = null)
    {
        var result = new FluentResults.Result<ProductListModel>();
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
        string apiUrl = $"https://apix.snappshop.ir/vendors/v1/{shopCode}/inventory/products?{category}{active}page={page}";
        using HttpClient client = new HttpClient();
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
            request.Headers.Add("snappshop-seller-code", "q7eWZN");

            //client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
            var response = await client.SendAsync(request);
            //response.EnsureSuccessStatusCode();
            var responseBody = await response.Content.ReadAsStringAsync();
            switch (response.StatusCode)
            {
                case System.Net.HttpStatusCode.OK:
                    var successData = JsonConvert.DeserializeObject<ProductListModel>(responseBody);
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
            var msg = $"page: {page} - ";
            if (categoryId != null)
            {
                msg = $"CategoryId: {categoryId} - ";
            }
            msg += ex.Message;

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
            var msg = $"page: {page} - ";
            if (categoryId != null)
            {
                msg = $"CategoryId: {categoryId} - ";
            }
            msg += ex.Message;
            if (ex.InnerException != null && !string.IsNullOrEmpty(ex.InnerException.Message))
            {
                msg += $", Inner: {ex.InnerException.Message}";
            }
            Serilog.Log.Error($"{GetThis()}: {msg}");
            //
            result.WithError(errorMessage: msg);
        }
        finally
        {
            client.Dispose();
        }

        return result.ConvertToDtxResult();
    }

    public async Task<Result<ProductInfoModel_Root>> ProductInfoAsync(string token, string shopCode, string id)
    {
        var result = new FluentResults.Result<ProductInfoModel_Root>();
        string apiUrl = $"https://apix.snappshop.ir/vendors/v1/{shopCode}/inventory/products/{id}";
        using HttpClient client = new HttpClient();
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
            request.Headers.Add("snappshop-seller-code", "q7eWZN");

            //client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
            var response = await client.SendAsync(request);
            //response.EnsureSuccessStatusCode();
            var responseBody = await response.Content.ReadAsStringAsync();
            switch (response.StatusCode)
            {
                case System.Net.HttpStatusCode.OK:
                    var successData = JsonConvert.DeserializeObject<ProductInfoModel_Root>(responseBody);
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
            var msg = $"id: {id} - ";
            msg += ex.Message;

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
            var msg = $"id: {id} - ";
            msg += ex.Message;
            if (ex.InnerException != null && !string.IsNullOrEmpty(ex.InnerException.Message))
            {
                msg += $", Inner: {ex.InnerException.Message}";
            }
            Serilog.Log.Error($"{GetThis()}: {msg}");
            //
            result.WithError(errorMessage: msg);
        }
        finally
        {
            client.Dispose();
        }

        return result.ConvertToDtxResult();
    }

    public async Task<Result<bool>> ProductChangeStatusAsync(string token, Status status, string shopCode, string productId)
    {
        var result = new FluentResults.Result<bool>();
        string apiUrl = $"https://apix.snappshop.ir/vendors/v1/{shopCode}/inventory/products/{productId}/status";
        using HttpClient client = new HttpClient();

        try
        {
            var model = new ProductChangeStatusModel
            {
                Status = status.ToString().ToLower(),
            };
            string json = JsonConvert.SerializeObject(model);

            var request = new HttpRequestMessage(HttpMethod.Put, apiUrl);
            request.Headers.Add("Authorization", "Bearer " + token);

            request.Headers.Add("x-client-type", "seller");
            request.Headers.Add("User-Agent", "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/133.0.0.0 Safari/537.36");
            request.Headers.Add("referer", "https://seller.snappshop.ir/");
            request.Headers.Add("origin", "https://seller.snappshop.ir");
            request.Headers.Add("x-origin", "https://seller.snappshop.ir");
            request.Headers.Add("priority", "u=1, i");
            request.Headers.Add("snappshop-seller-code", "q7eWZN");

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
        finally
        {
            client.Dispose();
        }

        return result.ConvertToDtxResult();
    }

    public async Task<Result<ProductResponseModel>> ProductInsertAsync(string token, string shopCode, Product product)
    {
        var result = new FluentResults.Result<ProductResponseModel>();

        string apiUrl = $"https://apix.snappshop.ir/vendors/v1/{shopCode}/inventory/products";
        using HttpClient client = new HttpClient();

        try
        {
            string json = JsonConvert.SerializeObject(product);
            var request = new HttpRequestMessage(HttpMethod.Post, apiUrl);
            request.Headers.Add("Authorization", "Bearer " + token);

            request.Headers.Add("x-client-type", "seller");
            request.Headers.Add("User-Agent", "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/133.0.0.0 Safari/537.36");
            request.Headers.Add("referer", "https://seller.snappshop.ir/");
            request.Headers.Add("origin", "https://seller.snappshop.ir");
            request.Headers.Add("x-origin", "https://seller.snappshop.ir");
            request.Headers.Add("priority", "u=1, i");
            request.Headers.Add("snappshop-seller-code", "q7eWZN");

            var content = new StringContent(json, null, "application/json");
            request.Content = content;
            var response = await client.SendAsync(request);
            //response.EnsureSuccessStatusCode();
            var responseBody = await response.Content.ReadAsStringAsync();

            switch (response.StatusCode)
            {
                case System.Net.HttpStatusCode.OK:
                    var successData = JsonConvert.DeserializeObject<ApiSuccessResponse<ProductResponseModel>>(responseBody);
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
            var msg = $"ProductId: {product.ProductId} - {ex.Message}";
            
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
            var msg = $"ProductId: {product.ProductId} - {ex.Message}";
            if (ex.InnerException != null && !string.IsNullOrEmpty(ex.InnerException.Message))
            {
                msg += $", Inner: {ex.InnerException.Message}";
            }
            Serilog.Log.Error($"{GetThis()}: {msg}");
            //
            result.WithError(errorMessage: msg);
        }
        finally
        {
            client.Dispose();
        }

        return result.ConvertToDtxResult();
    }

    public async Task<Result<bool>> ProductUpdateAsync(string token, string shopCode, string productId, ProductUpdateModel product)
    {
        var result = new FluentResults.Result<bool>();
        string apiUrl = $"https://apix.snappshop.ir/vendors/v1/{shopCode}/inventory/products/{productId}";
        using HttpClient client = new HttpClient();

        try
        {
            string json = JsonConvert.SerializeObject(product);
            var request = new HttpRequestMessage(HttpMethod.Put, apiUrl);
            request.Headers.Add("Authorization", "Bearer " + token);

            request.Headers.Add("x-client-type", "seller");
            request.Headers.Add("User-Agent", "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/133.0.0.0 Safari/537.36");
            request.Headers.Add("referer", "https://seller.snappshop.ir/");
            request.Headers.Add("origin", "https://seller.snappshop.ir");
            request.Headers.Add("x-origin", "https://seller.snappshop.ir");
            request.Headers.Add("priority", "u=1, i");
            request.Headers.Add("snappshop-seller-code", "q7eWZN");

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
        finally
        {
            client.Dispose();
        }

        return result.ConvertToDtxResult();
    }
}

