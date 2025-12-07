using Serilog;
using System.Net.Http;
using System.Net.Http.Json;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Crawler.Clients
{
    public class Mobile140ApiClient
    {
        private static readonly HttpClient HttpClient;
        private readonly JsonSerializerOptions _jsonOptions;

        static Mobile140ApiClient()
        {
            HttpClient = new HttpClient
            {
                BaseAddress = new Uri("https://services.mobile140.com/client/")
            };
            HttpClient.DefaultRequestHeaders.Add("Origin", "https://mobile140.com");
            HttpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", "undefined");
            HttpClient.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        }

        public Mobile140ApiClient(JsonSerializerOptions? jsonOptions = null)
        {
            _jsonOptions = jsonOptions ?? new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true,
                DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
            };
        }

        public async Task<Mobile140PreviewResponse?> GetPreviewAsync(string slug, CancellationToken cancellationToken = default)
        {
            var request = new Mobile140PreviewRequest
            {
                Slug = slug,
                CommentCount = 10,
                Types = new object?[] { null, "zarinplus" }
            };

            try
            {
                var content = new StringContent(JsonSerializer.Serialize(request, _jsonOptions), Encoding.UTF8, "application/json");
                var response = await HttpClient.PostAsync("Product/Preview", content, cancellationToken);
                if (!response.IsSuccessStatusCode)
                {
                    Log.Warning("Mobile140 preview request failed for {Slug} with HTTP {StatusCode}", slug, response.StatusCode);
                    return null;
                }

                return await response.Content.ReadFromJsonAsync<Mobile140PreviewResponse>(_jsonOptions, cancellationToken);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                Log.Error(ex, "Mobile140 preview request failed for {Slug}", slug);
                return null;
            }
        }
    }

    public sealed class Mobile140PreviewRequest
    {
        [JsonPropertyName("slug")]
        public string Slug { get; set; } = null!;

        [JsonPropertyName("commentCount")]
        public int CommentCount { get; set; }

        [JsonPropertyName("types")]
        public object?[]? Types { get; set; }
    }

    public sealed class Mobile140PreviewResponse
    {
        [JsonPropertyName("data")]
        public Mobile140Product? Data { get; set; }
    }

    public sealed class Mobile140Product
    {
        [JsonPropertyName("id")]
        public long Id { get; set; }

        [JsonPropertyName("slug")]
        public string? Slug { get; set; }

        [JsonPropertyName("title")]
        public string? Title { get; set; }

        [JsonPropertyName("enTitle")]
        public string? EnTitle { get; set; }

        [JsonPropertyName("category")]
        public Mobile140Category? Category { get; set; }

        [JsonPropertyName("brand")]
        public Mobile140Brand? Brand { get; set; }

        [JsonPropertyName("variants")]
        public List<Mobile140Variant>? Variants { get; set; }
    }

    public sealed class Mobile140Category
    {
        [JsonPropertyName("id")]
        public long Id { get; set; }

        [JsonPropertyName("name")]
        public string? Name { get; set; }

        [JsonPropertyName("display")]
        public string? Display { get; set; }
    }

    public sealed class Mobile140Brand
    {
        [JsonPropertyName("name")]
        public string? Name { get; set; }

        [JsonPropertyName("display")]
        public string? Display { get; set; }
    }

    public sealed class Mobile140Variant
    {
        [JsonPropertyName("id")]
        public long Id { get; set; }

        [JsonPropertyName("options")]
        public List<Mobile140Option>? Options { get; set; }

        [JsonPropertyName("attributes")]
        public List<Mobile140Attribute>? Attributes { get; set; }
    }

    public sealed class Mobile140Option
    {
        [JsonPropertyName("id")]
        public long Id { get; set; }

        [JsonPropertyName("type")]
        public Mobile140OptionType? Type { get; set; }

        [JsonPropertyName("amount")]
        public long Amount { get; set; }

        [JsonPropertyName("stock")]
        public string? Stock { get; set; }

        [JsonPropertyName("isShowPrice")]
        public bool IsShowPrice { get; set; }

        [JsonPropertyName("rebate")]
        public Mobile140Rebate? Rebate { get; set; }
    }

    public sealed class Mobile140OptionType
    {
        [JsonPropertyName("id")]
        public long Id { get; set; }

        [JsonPropertyName("name")]
        public string? Name { get; set; }
    }

    public sealed class Mobile140Rebate
    {
        [JsonPropertyName("amount")]
        public long Amount { get; set; }
    }

    public sealed class Mobile140Attribute
    {
        [JsonPropertyName("title")]
        public string? Title { get; set; }

        [JsonPropertyName("name")]
        public string? Name { get; set; }

        [JsonPropertyName("display")]
        public string? Display { get; set; }
    }
}
