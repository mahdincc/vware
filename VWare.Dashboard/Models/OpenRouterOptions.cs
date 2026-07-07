namespace VWare.Dashboard.Models;

public sealed class OpenRouterOptions
{
    public const string SectionName = "OpenRouter";

    public bool Enabled { get; set; } = true;
    public string ApiKey { get; set; } = string.Empty;
    public string BaseUrl { get; set; } = "https://openrouter.ai/api/v1";
    public string Model { get; set; } = "openrouter/free";
    public List<string> FallbackModels { get; set; } = new()
    {
        "tngtech/tng-r1t-chimera:free",
        "stepfun/step-3.5-flash:free",
        "nvidia/nemotron-3-nano-30b-a3b:free",
        "arcee-ai/trinity-large-preview:free",
        "upstage/solar-pro-3:free"
    };
    public int MaxTokens { get; set; } = 2048;
    public double Temperature { get; set; } = 0.7;
    public int TimeoutSeconds { get; set; } = 60;
}
