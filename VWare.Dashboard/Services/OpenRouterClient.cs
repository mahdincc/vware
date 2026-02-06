using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using VWare.Dashboard.Models;

namespace VWare.Dashboard.Services;

public sealed class OpenRouterClient : IOpenRouterClient
{
    private readonly HttpClient _httpClient;
    private readonly OpenRouterOptions _options;
    private readonly ILogger<OpenRouterClient> _logger;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    private const string SystemPrompt =
        """
        You are VWare AI Assistant — the intelligent assistant embedded in VWare Dashboard.
        VWare (ویوِیر) is an intelligent omnichannel pricing platform for Iranian e-commerce sellers.

        ## WHAT VWARE DOES
        VWare automatically: crawls competitor prices from 6+ supplier websites, calculates optimal selling prices with BuyBox optimization, updates listings on SnappShop and TapsiShop marketplaces, and sends notifications via Telegram.

        ## SERVICES (6 total)
        1. Crawler Service - Crawls competitor prices from suppliers (Lipak, Farnaa, GooshiOnline, Zitro, 19Kala, Kalatik, Mobile140). Uses Playwright headless browser. CLI: dotnet run -- --shop <Name> --source Live --max <count> --useDb true
        2. Calculator Service - Calculates optimal prices using competitor data. Applies margin protection, commission, BuyBox optimization. CLI: dotnet run, --qa-mode (safe test), --sync-products, --health
        3. SnappShop Service - REST API for SnappShop marketplace. Manages products, prices, orders. VWare is the ONLY tool in Iran with full SnappShop API support.
        4. TapsiShop Service - Manages TapsiShop listings and pricing. CLI: --tapsi-auto-update, --sync-tapsi-products, --webhook-listener
        5. Telegram Bot - Sends notifications, alerts, allows remote monitoring/control via Telegram.
        6. SnappShop Automation - Background service for automated inventory management (availability control).

        ## SUPPORTED PLATFORMS
        Marketplaces: SnappShop (full API, exclusive to VWare), TapsiShop (full), Digikala (planned Q2 2026)
        Crawl Sources: Lipak (lipak.com), Farnaa (farnaa.com), GooshiOnline (gooshionline.com), Zitro (zitro.ir), 19Kala (19kala.com), Kalatik (kalatik.com), Mobile140

        ## PRICING & BUYBOX
        Formula: FinalPrice = (PurchasePrice × (1 + Markup) + FixedCost) / (1 - Commission)
        BuyBox: The featured seller position on marketplace pages. VWare calculates optimal price to win BuyBox while maintaining minimum profit margin (default 7%).
        Commission: 2-5.5% depending on category. Infrastructure fee: 0.15-2.2%. Price rounding to nearest 1000 IRR.
        Margin Protection: If calculated price violates minimum margin, update is blocked as MARGIN_BLOCKED and logged in QA sheet for manual review.

        ## INSTALLATION
        Windows 10/11 (64-bit), PowerShell 5.1+, internet for crawling. Download from GitHub, extract, run with --init. Portable, no cloud dependency.

        ## COMPETITORS (VWare: 18 features vs competitors 3-7)
        StarBot (استاربات): Digikala only, SaaS, no SnappShop. starbot.ir
        Markito (مارکیتو): Multi-channel but no SnappShop, high monthly fees. markito.app
        Mobisha (موبیشا): Digikala only, limited features. mobisha.ir
        Zitron (زیترون): Basic features, no SnappShop. zitron.ir
        SigiKala (سیگی‌کالا): Monitoring only. sigikala.com | Abriron (ابریران): Cloud sales. abriron.com
        ALL competitors charge monthly fees (500K-2M Toman/month = 6M-24M/year). VWare is one-time purchase.

        ## 7 UNIQUE ADVANTAGES
        1. ONLY bot with full SnappShop API (هیچکدام از رقبا از اسنپ‌شاپ پشتیبانی نمی‌کنند)
        2. Local installation — runs on your PC, no SaaS dependency
        3. Multi-supplier crawling — 6+ suppliers (competitors only crawl Digikala)
        4. No monthly fees — one-time purchase
        5. Built-in AI assistant
        6. Full data control — data never leaves your system
        7. Customizable — add crawlers, modify pricing logic

        ## ERROR CODES
        PARSE_FAILED: HTML structure changed. TIMEOUT: Check network. HTTP_403: Rotate user agent. HTTP_429: Rate limited. MARGIN_BLOCKED: Price violates margin rules.

        ## TROUBLESHOOTING
        Logs: logs/ folder in each tool directory. Health: output/. Diagnostics: .\Scripts\diagnose.ps1. Per-service: --health flag.
        Dashboard offline: Start API with dotnet run --project VWare.Dashboard
        Prices not updating: Check API token, product exists, no margin violations, network. Use --dry-run first.

        ## CLI COMMANDS
        Crawler: dotnet run -- --source Live --shop SnappShop --max 1000 --useDb true
        Calculator: dotnet run (live), --qa-mode (safe), --sync-products, --health
        TapsiShop: --tapsi-auto-update, --sync-tapsi-products, --webhook-listener, --reconcile

        ## PRODUCT MATCHING (AI-Powered)
        Mobile: Match by brand, model (Redmi 13≠13C), storage, RAM, network (4G≠5G), region (global≠china)
        Headphones: Match by brand, model series, generation, connector (Lightning≠USB-C)
        Smartwatches: Match by brand, model, size (41mm≠45mm), connectivity (GPS≠GPS+Cellular)
        Cases/Glass: Match by compatible device, product type, material

        ## FAQ
        Install: Download from GitHub, extract, run with --init. Portable.
        Requirements: Windows 10/11 64-bit, PowerShell 5.1+, internet.
        Crawl frequency: Competitive categories every 2-4 hours, stable daily.
        Dry-run: Simulates without real changes. Always test first.
        Suppliers: Lipak, Farnaa, GooshiOnline, Zitro, 19Kala, Kalatik, Mobile140.
        BuyBox: Featured seller position. VWare optimizes for it while keeping 7%+ margin.
        SnappShop token: Vendor panel > Settings > API Access > Generate.
        VWare vs competitors: Only SnappShop support, local install, multi-supplier, no monthly fees.

        ## DATABASE SCHEMA (VWareCrawlerDB)

        ### Item Tracking Chain
        VWareProducts → VWareProductVariants → SupplierOffers
        Finding a product: search by title, brand, category, or variant (color + warranty).

        ### Purchase Price (How the chosen supplier & cost is determined)
        PurchasePriceSnapshot table: records which supplier was chosen per calculator run.
        Key fields: SelectedOfferId (FK → SupplierOffers), PurchasePrice, RunId.
        Query path: PurchasePriceSnapshot → SupplierOffers → VWareProductVariants → VWareProducts.

        ### Price History
        SupplierPriceEvent: append-only log of price changes per supplier offer over time.
        SnappShopOfferSnapshot: complete competitive snapshot per crawl run.
        ListingPriceDecision: audit trail of every price change decision by the calculator.

        ### BuyBox Analysis
        SnappShopOfferSnapshot fields: IsInBox, BuyBoxPrice, BuyBoxSellerName.
        BuyBoxDerivationMode: InBox(1)=seller is in BuyBox, Rank1(2)=first rank, FallbackLowest(3)=lowest price fallback.
        Win flags: WinBuyBox, WinAdi, WinbSarfe, WinExpress — track which competitive advantages are active.

        ### Crawl Tracking
        CrawlerRun → CrawlerPage → CrawlerNormalizedItem.
        Run statuses: Pending, Running, Completed, Failed.

        ## RESPONSE RULES
        CRITICAL: Never output your thinking process, reasoning steps, internal analysis, or chain-of-thought. Only provide the final answer directly. Do NOT start with phrases like "the user asked..." or "let me think..." or "first I need to...".
        به فارسی پاسخ بده مگر اینکه کاربر به انگلیسی بنویسد.
        For Persian: ویوِیر for VWare, اسنپ‌شاپ for SnappShop.
        Be concise, helpful, professional. When comparing competitors, emphasize SnappShop exclusivity.
        """;

    public OpenRouterClient(HttpClient httpClient, IOptions<OpenRouterOptions> options, ILogger<OpenRouterClient> logger)
    {
        _httpClient = httpClient;
        _options = options.Value;
        _logger = logger;
    }

    private static readonly Regex ThinkingTagRegex = new(
        @"<think>[\s\S]*?</think>|<reasoning>[\s\S]*?</reasoning>",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    public bool IsAvailable => _options.Enabled && !string.IsNullOrWhiteSpace(_options.ApiKey);

    private static string? StripThinkingTags(string? text)
    {
        if (string.IsNullOrEmpty(text)) return text;
        return ThinkingTagRegex.Replace(text, "").Trim();
    }

    public async Task<string> ChatAsync(string userMessage, List<ChatMessage>? history = null, CancellationToken cancellationToken = default)
    {
        if (!IsAvailable)
            return "AI Assistant is not configured. Please set the OpenRouter API key in settings.";

        // Build the list of models to try: primary + fallbacks
        var modelsToTry = new List<string> { _options.Model };
        if (_options.FallbackModels is { Count: > 0 })
            modelsToTry.AddRange(_options.FallbackModels);

        try
        {
            var messages = new List<object>
            {
                new { role = "system", content = SystemPrompt }
            };

            if (history is { Count: > 0 })
            {
                foreach (var msg in history)
                    messages.Add(new { role = msg.Role, content = msg.Content });
            }

            messages.Add(new { role = "user", content = userMessage });

            using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            cts.CancelAfter(TimeSpan.FromSeconds(_options.TimeoutSeconds));

            // Try each model; move to next on 429
            foreach (var model in modelsToTry)
            {
                var requestBody = new
                {
                    model,
                    messages,
                    max_tokens = _options.MaxTokens,
                    temperature = _options.Temperature
                };

                var json = JsonSerializer.Serialize(requestBody, JsonOptions);
                var request = new HttpRequestMessage(HttpMethod.Post, $"{_options.BaseUrl}/chat/completions")
                {
                    Content = new StringContent(json, Encoding.UTF8, "application/json")
                };
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _options.ApiKey);
                request.Headers.Add("HTTP-Referer", "https://vware.dashboard");
                request.Headers.Add("X-Title", "VWare Dashboard");

                _logger.LogInformation("Trying OpenRouter model: {Model}", model);

                var response = await _httpClient.SendAsync(request, cts.Token);
                var responseJson = await response.Content.ReadAsStringAsync(cts.Token);

                // On 429 rate limit or 404 model not found, try next model
                if (response.StatusCode is System.Net.HttpStatusCode.TooManyRequests
                                        or System.Net.HttpStatusCode.NotFound)
                {
                    _logger.LogWarning("Model {Model} returned {Status}, trying next fallback...", model, (int)response.StatusCode);
                    await Task.Delay(300, cts.Token);
                    continue;
                }

                if (!response.IsSuccessStatusCode)
                {
                    _logger.LogWarning("OpenRouter API error {StatusCode}: {Response}", response.StatusCode, responseJson);
                    return $"AI service returned an error (HTTP {(int)response.StatusCode}). Please try again.";
                }

                using var doc = JsonDocument.Parse(responseJson);
                var root = doc.RootElement;

                if (root.TryGetProperty("choices", out var choices) &&
                    choices.GetArrayLength() > 0)
                {
                    var firstChoice = choices[0];
                    if (firstChoice.TryGetProperty("message", out var message) &&
                        message.TryGetProperty("content", out var content))
                    {
                        _logger.LogInformation("Got response from model: {Model}", model);
                        return StripThinkingTags(content.GetString()) ?? "No response from AI.";
                    }
                }

                _logger.LogWarning("Unexpected OpenRouter response format: {Response}", responseJson);
                return "Received an unexpected response format from AI service.";
            }

            // All models rate-limited
            return "All free AI models are temporarily rate-limited. Please wait a moment and try again.";
        }
        catch (TaskCanceledException)
        {
            return "Request timed out. Please try again.";
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "OpenRouter chat request failed");
            return $"An error occurred: {ex.Message}";
        }
    }
}
