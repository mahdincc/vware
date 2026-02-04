namespace VWare.Dashboard.Models;

public sealed class OpenRouterOptions
{
    public const string SectionName = "OpenRouter";

    public bool Enabled { get; set; } = true;
    public string ApiKey { get; set; } = string.Empty;
    public string BaseUrl { get; set; } = "https://openrouter.ai/api/v1";
    public string Model { get; set; } = "tngtech/deepseek-r1t2-chimera:free";
    public List<string> FallbackModels { get; set; } = new()
    {
        "meta-llama/llama-3.3-70b-instruct:free",
        "deepseek/deepseek-chat-v3-0324:free",
        "qwen/qwen3-235b-a22b-07-25:free",
        "openrouter/auto"
    };
    public int MaxTokens { get; set; } = 1024;
    public double Temperature { get; set; } = 0.7;
    public int TimeoutSeconds { get; set; } = 60;
}
