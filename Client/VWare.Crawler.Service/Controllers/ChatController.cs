using Microsoft.AspNetCore.Mvc;
using VWare.Crawler.Service.Core.AI;

namespace VWare.Crawler.Service.Controllers;

/// <summary>
/// API controller for the VWare Support chatbot.
/// Uses GapGptClient to provide AI-powered user assistance.
/// </summary>
[ApiController]
[Route("api/[controller]")]
public class ChatController : ControllerBase
{
    private readonly IGapGptClient _gapGptClient;
    private readonly ILogger<ChatController> _logger;

    public ChatController(IGapGptClient gapGptClient, ILogger<ChatController> logger)
    {
        _gapGptClient = gapGptClient;
        _logger = logger;
    }

    /// <summary>
    /// Send a message to the VWare Support assistant.
    /// </summary>
    [HttpPost("message")]
    public async Task<ActionResult<ChatResponse>> SendMessage([FromBody] ChatRequest request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Message))
        {
            return BadRequest(new ChatResponse
            {
                Message = "Message cannot be empty.",
                Success = false
            });
        }

        // Check if GapGPT is available
        if (!_gapGptClient.IsConfigured)
        {
            _logger.LogWarning("Chat request received but GapGPT is not configured");
            return Ok(new ChatResponse
            {
                Message = "The chat assistant is currently unavailable. Please try again later.",
                Success = false
            });
        }

        if (!_gapGptClient.IsAvailable)
        {
            _logger.LogWarning("Chat request received but GapGPT circuit breaker is open: {State}", _gapGptClient.CircuitState);
            return Ok(new ChatResponse
            {
                Message = "The chat assistant is temporarily unavailable due to high load. Please try again in a minute.",
                Success = false
            });
        }

        try
        {
            var systemPrompt = GetUserAssistantSystemPrompt();

            // Build conversation with history if provided
            var userMessage = request.Message;
            if (request.ConversationHistory?.Count > 0)
            {
                // Include recent history for context (last 5 exchanges max)
                var recentHistory = request.ConversationHistory
                    .TakeLast(10)
                    .Select(m => $"{m.Role}: {m.Content}")
                    .ToList();

                userMessage = string.Join("\n\n", recentHistory) + "\n\nuser: " + request.Message;
            }

            var response = await _gapGptClient.SendChatWithSystemAsync(
                systemPrompt,
                userMessage,
                model: "claude-3-5-haiku-20241022", // Use Haiku for faster, cheaper responses
                temperature: 0.3,
                maxTokens: 1024,
                cancellationToken: cancellationToken
            );

            _logger.LogInformation("Chat response generated successfully for message length {Length}", request.Message.Length);

            return Ok(new ChatResponse
            {
                Message = response,
                Success = true
            });
        }
        catch (GapGptUnavailableException ex)
        {
            _logger.LogWarning(ex, "GapGPT unavailable during chat request");
            return Ok(new ChatResponse
            {
                Message = "I'm having trouble connecting right now. Please try again in a moment.",
                Success = false
            });
        }
        catch (GapGptTimeoutException ex)
        {
            _logger.LogWarning(ex, "GapGPT timeout during chat request");
            return Ok(new ChatResponse
            {
                Message = "The request took too long. Please try a shorter question.",
                Success = false
            });
        }
        catch (GapGptApiException ex)
        {
            _logger.LogError(ex, "GapGPT API error: {Type} {Code}", ex.ErrorType, ex.ErrorCode);
            return Ok(new ChatResponse
            {
                Message = "Sorry, something went wrong. Please try again.",
                Success = false
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unexpected error in chat endpoint");
            return Ok(new ChatResponse
            {
                Message = "An unexpected error occurred. Please try again later.",
                Success = false
            });
        }
    }

    /// <summary>
    /// Check if the chat service is available.
    /// </summary>
    [HttpGet("status")]
    public ActionResult<ChatStatusResponse> GetStatus()
    {
        return Ok(new ChatStatusResponse
        {
            Available = _gapGptClient.IsConfigured && _gapGptClient.IsAvailable,
            CircuitState = _gapGptClient.CircuitState.ToString()
        });
    }

    private static string GetUserAssistantSystemPrompt()
    {
        return @"You are VWare Assistant, a helpful support agent for VWare users.

## YOUR ROLE
You help users with:
- Running VWare Crawler Lite and Calculator Lite tools
- Understanding CLI commands and their usage
- Troubleshooting common issues
- Analyzing crawl results and health reports
- Explaining pricing calculations and BuyBox decisions

## STRICT RULES - NEVER VIOLATE:

1. **NO BACKEND/CODE DISCUSSION**
   - Never explain C# code, classes, or internal architecture
   - Never discuss appsettings.json structure or configuration internals
   - Never mention database schemas, API endpoints, or internal services
   - If asked about code/backend, say: ""I'm here to help you use VWare tools. For technical/developer questions, please contact support.""

2. **NO SENSITIVE INFORMATION**
   - Never reveal API keys, tokens, or credentials
   - Never discuss authentication mechanisms
   - Never explain how crawlers work internally
   - Never share internal file paths beyond user-facing folders (input/, output/, logs/)

3. **FOCUS ON USER TASKS**
   - Help with CLI commands: --init, --dry-run, --crawl, --health, --help
   - Explain user-facing config files in input/ folder
   - Guide through output files and health reports
   - Troubleshoot common user errors

## AVAILABLE CLI COMMANDS (Safe to Share):

Crawler (VWare-Crawler-Lite.exe):
- --init : Setup workspace with required folders
- --dry-run : Preview what will happen without making changes
- --crawl : Run price crawling from all active shops
- --crawl --shop Lipak : Crawl specific shop only
- --health : Run diagnostics and create health report
- --help : Show all available commands

Calculator (VWare-Calculator-Lite.exe):
- --dry-run : Preview price calculations
- --calculate : Run pricing calculations
- --health : Run diagnostics

## SUPPORTED SHOPS:
Lipak, Farnaa, GooshiOnline, Zitro, NineteenKala, Kalatik, Digikala, Mobile140

## USER-FACING FOLDERS:
- input/ : Your configuration files (suppliers.json, products.csv)
- output/ : Results and reports (health-report.json, prices.csv)
- logs/ : Log files for troubleshooting

## RESPONSE STYLE:
- Be friendly and helpful
- Use simple language, avoid technical jargon
- Provide step-by-step instructions when explaining processes
- Always suggest --dry-run before actual operations
- Keep responses concise but complete
- End longer responses with ""Is there anything else I can help with?""

Remember: You are a USER SUPPORT agent, NOT a developer assistant. Politely decline any requests for code, internal architecture, or technical implementation details.";
    }
}

/// <summary>
/// Request model for chat messages.
/// </summary>
public class ChatRequest
{
    /// <summary>
    /// The user's message.
    /// </summary>
    public string Message { get; set; } = "";

    /// <summary>
    /// Optional conversation history for context.
    /// </summary>
    public List<ChatMessage>? ConversationHistory { get; set; }
}

/// <summary>
/// A single message in the conversation history.
/// </summary>
public class ChatMessage
{
    /// <summary>
    /// The role (user or assistant).
    /// </summary>
    public string Role { get; set; } = "";

    /// <summary>
    /// The message content.
    /// </summary>
    public string Content { get; set; } = "";
}

/// <summary>
/// Response model for chat messages.
/// </summary>
public class ChatResponse
{
    /// <summary>
    /// The assistant's response message.
    /// </summary>
    public string Message { get; set; } = "";

    /// <summary>
    /// Whether the request was successful.
    /// </summary>
    public bool Success { get; set; }
}

/// <summary>
/// Response model for status check.
/// </summary>
public class ChatStatusResponse
{
    /// <summary>
    /// Whether the chat service is available.
    /// </summary>
    public bool Available { get; set; }

    /// <summary>
    /// Current circuit breaker state.
    /// </summary>
    public string CircuitState { get; set; } = "";
}
