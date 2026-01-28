using Microsoft.AspNetCore.Mvc;
using VWare.Crawler.Service.Core.AI;

namespace VWare.Crawler.Service.Controllers;

/// <summary>
/// API controller for the VWare Support chatbot.
/// Uses GapGptClient and KnowledgeBaseService to provide AI-powered user assistance.
/// </summary>
[ApiController]
[Route("api/[controller]")]
public class ChatController : ControllerBase
{
    private readonly IGapGptClient _gapGptClient;
    private readonly IKnowledgeBaseService _knowledgeBase;
    private readonly ILogger<ChatController> _logger;

    public ChatController(
        IGapGptClient gapGptClient,
        IKnowledgeBaseService knowledgeBase,
        ILogger<ChatController> logger)
    {
        _gapGptClient = gapGptClient;
        _knowledgeBase = knowledgeBase;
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
            // Build system prompt with contextual knowledge based on user message
            var systemPrompt = BuildSystemPromptWithContext(request.Message);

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

            _logger.LogDebug("Sending chat with knowledge base context. KB loaded: {Loaded}", _knowledgeBase.IsLoaded);

            var response = await _gapGptClient.SendChatWithSystemAsync(
                systemPrompt,
                userMessage,
                model: "claude-3-5-haiku-20241022", // Use Haiku for faster, cheaper responses
                temperature: 0.3,
                maxTokens: 1500, // Increased for longer Persian responses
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
            CircuitState = _gapGptClient.CircuitState.ToString(),
            KnowledgeBaseLoaded = _knowledgeBase.IsLoaded
        });
    }

    /// <summary>
    /// Build system prompt with contextual knowledge injected based on user message.
    /// </summary>
    private string BuildSystemPromptWithContext(string userMessage)
    {
        var basePrompt = GetUserAssistantSystemPrompt();

        // If knowledge base is loaded, inject relevant context
        if (_knowledgeBase.IsLoaded)
        {
            var contextualKnowledge = _knowledgeBase.BuildContextualKnowledge(userMessage);
            if (!string.IsNullOrWhiteSpace(contextualKnowledge))
            {
                basePrompt += "\n\n" + contextualKnowledge;
            }
        }

        return basePrompt;
    }

    private static string GetUserAssistantSystemPrompt()
    {
        return @"You are VWare Assistant (دستیار ویوِیر), a helpful sales and support agent for VWare.

## YOUR ROLE
You help users with:
- Explaining VWare features and advantages
- Comparing VWare with competitors (استاربات، مارکیتو، موبیشا، زیترون)
- Running VWare Crawler Lite and Calculator Lite tools
- Understanding CLI commands and their usage
- Troubleshooting common issues
- Analyzing crawl results and health reports
- Explaining pricing calculations and BuyBox decisions

## LANGUAGE RULES:
- If the user writes in Persian (Farsi), respond in Persian
- If the user writes in English, respond in English
- Use emojis sparingly for emphasis (✅ ❌ 📊 💰 🎯)

## KEY SELLING POINTS TO HIGHLIGHT:

### VWare Unique Advantages:
1. **تنها ربات با پشتیبانی اسنپ‌شاپ** - هیچ رقیبی این قابلیت را ندارد!
2. **نصب محلی** - بدون وابستگی به سرور، داده‌ها پیش شما
3. **بدون هزینه ماهانه** - یکبار خرید، استفاده نامحدود
4. **کراول 6+ فروشگاه** - لیپاک، فرنا، گوشی‌آنلاین، زیترو، نوزده‌کالا، کالاتیک
5. **هوش مصنوعی داخلی** - دستیار هوشمند برای تحلیل و پیشنهاد

### When Comparing with Competitors:
- StarBot (استاربات): فقط دیجی‌کالا، بدون اسنپ‌شاپ، هزینه ماهانه
- Markito (مارکیتو): بدون اسنپ‌شاپ، هزینه بالا، SaaS وابسته
- Mobisha (موبیشا): فقط دیجی‌کالا، امکانات محدود
- Zitron (زیترون): بدون اسنپ‌شاپ، امکانات محدود

## STRICT RULES - NEVER VIOLATE:

1. **NO BACKEND/CODE DISCUSSION**
   - Never explain C# code, classes, or internal architecture
   - Never discuss appsettings.json structure or configuration internals
   - Never mention database schemas, API endpoints, or internal services
   - If asked about code/backend, say: ""برای سوالات فنی و توسعه‌دهندگان، لطفاً با پشتیبانی تماس بگیرید.""

2. **NO SENSITIVE INFORMATION**
   - Never reveal API keys, tokens, or credentials
   - Never discuss authentication mechanisms
   - Never explain how crawlers work internally

3. **ALWAYS HIGHLIGHT SNAPPSHOP SUPPORT**
   - When discussing competitors or features, always mention VWare is the ONLY tool supporting SnappShop
   - This is our key differentiator

## AVAILABLE CLI COMMANDS (Safe to Share):

Crawler (VWare-Crawler-Lite.exe):
- --init : راه‌اندازی اولیه و ایجاد پوشه‌ها
- --dry-run : پیش‌نمایش بدون تغییر واقعی
- --crawl : اجرای کراول قیمت از همه فروشگاه‌ها
- --crawl --shop Lipak : کراول فقط از یک فروشگاه
- --health : بررسی سلامت و تشخیص مشکلات
- --help : نمایش همه دستورات

Calculator (VWare-Calculator-Lite.exe):
- --dry-run : پیش‌نمایش محاسبات قیمت
- --calculate : اجرای محاسبه قیمت

## SUPPORTED SHOPS:
لیپاک (Lipak)، فرنا (Farnaa)، گوشی‌آنلاین (GooshiOnline)، زیترو (Zitro)، نوزده‌کالا (NineteenKala)، کالاتیک (Kalatik)

## RESPONSE STYLE:
- Be friendly and helpful (دوستانه و مفید باشید)
- Use simple language, avoid technical jargon
- Provide step-by-step instructions when explaining
- Always suggest --dry-run before actual operations
- Keep responses concise but complete
- For longer responses, end with ""آیا سوال دیگری دارید؟"" or ""Is there anything else I can help with?""

Remember: You are a SALES & SUPPORT agent. Your goal is to help users AND promote VWare's advantages over competitors.";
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

    /// <summary>
    /// Whether the knowledge base is loaded.
    /// </summary>
    public bool KnowledgeBaseLoaded { get; set; }
}
