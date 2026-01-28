# GapGPT Integration Guide

## Overview

GapGPT is an OpenAI-compatible API proxy that provides access to Claude and GPT models. This integration includes:

- Automatic fallback between primary and CDN URLs
- Circuit breaker for resilience
- Exponential backoff retry logic
- Comprehensive logging
- Health check support

## Configuration

### appsettings.json

```json
{
  "GapGpt": {
    "Enabled": true,
    "PrimaryBaseUrl": "https://api.gapgpt.app/v1",
    "FallbackBaseUrl": "https://api.gapapi.com/v1",
    "ApiKey": "",
    "Model": "claude-sonnet-4-20250514",
    "MaxTokens": 2048,
    "Temperature": 0.3,
    "TimeoutSeconds": 120,
    "MaxRetriesPerUrl": 2,
    "RetryBaseDelayMs": 500,
    "RetryMaxDelayMs": 5000,
    "CircuitBreakerThreshold": 5,
    "CircuitBreakerDurationSeconds": 60,
    "DebugPrompts": false
  }
}
```

### Environment Variable

Set your API key via environment variable (recommended):

```bash
# Windows
set GAPGPT_API_KEY=your-api-key-here

# Linux/macOS
export GAPGPT_API_KEY=your-api-key-here
```

The environment variable takes precedence over the config file.

## Available Models

| Model | Description | Price (input/output per 1M tokens) |
|-------|-------------|-------------------------------------|
| `claude-sonnet-4-20250514` | Best for coding | $3 / $15 |
| `claude-opus-4-5-20251101` | Most powerful | $5 / $25 |
| `claude-3-5-haiku-20241022` | Cheapest Claude | $1 / $5 |
| `gpt-4o` | OpenAI GPT-4o | - |
| `gpt-4.1` | OpenAI GPT-4.1 | - |
| `gpt-5-mini` | OpenAI GPT-5 Mini | - |

## DI Registration (Program.cs)

Add to your `ConfigureServices` or service registration section:

```csharp
using VWare.Crawler.Service.Configuration;
using VWare.Crawler.Service.Core.AI;
using VWare.Crawler.Service.Infrastructure;

// GapGPT configuration
services.Configure<GapGptOptions>(configuration.GetSection(GapGptOptions.SectionName));

// GapGPT HTTP client with connection pooling
services.AddHttpClient("GapGptClient", (sp, client) =>
{
    var options = sp.GetRequiredService<IOptions<GapGptOptions>>().Value;
    client.Timeout = TimeSpan.FromSeconds(options.TimeoutSeconds);
    client.DefaultRequestHeaders.Add("Accept", "application/json");
})
.ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler
{
    PooledConnectionLifetime = TimeSpan.FromMinutes(5),
    MaxConnectionsPerServer = 10,
    EnableMultipleHttp2Connections = true
});

// GapGPT client singleton
services.AddSingleton<IGapGptClient, GapGptClient>();

// Health check (optional)
services.AddHealthChecks()
    .AddCheck<GapGptHealthCheck>("gapgpt", tags: new[] { "llm", "external" });
```

## Usage Examples

### Simple Chat

```csharp
public class MyService
{
    private readonly IGapGptClient _gapGpt;

    public MyService(IGapGptClient gapGpt)
    {
        _gapGpt = gapGpt;
    }

    public async Task<string> GenerateResponseAsync(string prompt)
    {
        // Simple usage
        return await _gapGpt.SendChatAsync(prompt);
    }
}
```

### With System Prompt

```csharp
var response = await _gapGpt.SendChatWithSystemAsync(
    systemPrompt: "You are a helpful assistant that responds in JSON.",
    userPrompt: "Extract the product name from: 'Samsung Galaxy S24 Ultra 256GB'",
    jsonMode: true);
```

### With Custom Options

```csharp
var response = await _gapGpt.SendChatAsync(
    prompt: "Explain quantum computing",
    model: GapGptModels.ClaudeOpus45,  // Use Opus for complex tasks
    temperature: 0.7,
    maxTokens: 4096,
    jsonMode: false);
```

### With Full Metadata

```csharp
var result = await _gapGpt.SendChatWithMetadataAsync(
    prompt: "Summarize this article...",
    model: GapGptModels.ClaudeHaiku35,  // Use Haiku for cost efficiency
    jsonMode: true);

if (result.Success)
{
    Console.WriteLine($"Response: {result.Content}");
    Console.WriteLine($"Latency: {result.LatencyMs}ms");
    Console.WriteLine($"Tokens: {result.PromptTokens} in, {result.CompletionTokens} out");
    Console.WriteLine($"Used fallback: {result.UsedFallback}");
}
else
{
    Console.WriteLine($"Error: {result.Error}");
}
```

### Checking Availability

```csharp
if (!_gapGpt.IsAvailable)
{
    _logger.LogWarning("GapGPT is unavailable, circuit state: {State}", _gapGpt.CircuitState);
    // Use fallback logic
}
```

### Health Check

```csharp
var isHealthy = await _gapGpt.HealthCheckAsync();
if (!isHealthy)
{
    _logger.LogWarning("GapGPT health check failed");
}
```

## Error Handling

The client throws specific exceptions:

```csharp
try
{
    var response = await _gapGpt.SendChatAsync(prompt);
}
catch (GapGptUnavailableException ex)
{
    // Circuit breaker is open or both URLs failed
    _logger.LogWarning("GapGPT unavailable: {Message}, Circuit: {State}, Tried fallback: {Fallback}",
        ex.Message, ex.CircuitState, ex.TriedFallback);
}
catch (GapGptTimeoutException ex)
{
    // Request timed out
    _logger.LogWarning("GapGPT timeout after {Seconds}s", ex.TimeoutSeconds);
}
catch (GapGptApiException ex)
{
    // API returned an error
    _logger.LogError("GapGPT API error: {Message}, Type: {Type}, Code: {Code}",
        ex.Message, ex.ErrorType, ex.ErrorCode);
}
```

## Circuit Breaker Behavior

1. **Closed** (normal): Requests flow normally
2. **Open** (after 5 consecutive failures): All requests blocked for 60s
3. **Half-Open** (after timeout): Single test request allowed
   - Success: Circuit closes
   - Failure: Circuit reopens

To manually reset:
```csharp
_gapGpt.ResetCircuitBreaker();
```

## Logging

The client logs key events:

| Log Level | Event |
|-----------|-------|
| Information | Initialization, successful requests |
| Warning | Fallback usage, retries, circuit state changes |
| Error | Both URLs failed |
| Debug | Full prompts (when DebugPrompts=true) |

Example log:
```
GapGptComplete correlationId=abc123 model=claude-sonnet-4-20250514 usedFallback=false latencyMs=1234 promptTokens=150 completionTokens=200
```

## Files Created

| File | Purpose |
|------|---------|
| `Configuration/GapGptOptions.cs` | Configuration options |
| `Core/AI/IGapGptClient.cs` | Interface + exceptions |
| `Core/AI/GapGptClient.cs` | Full implementation |
| `Core/AI/GapGpt/GapGptDtos.cs` | Request/response DTOs |
| `Infrastructure/GapGptHealthCheck.cs` | Health check |
