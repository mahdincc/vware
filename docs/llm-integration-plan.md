# VWare Local LLM Integration Plan
## Qwen3:8b via Ollama - Architecture & Implementation Guide

**Version:** 1.0
**Date:** 2025-01-26
**Status:** Draft for Review

---

## Executive Summary

This document outlines the integration of a local Qwen3:8b model (via Ollama) into VWare for non-critical workflow enrichment. The LLM acts as an **assistant only** - all core business logic remains deterministic. Integration follows existing patterns established by `ClaudeClient` while adapting for Ollama's API structure.

---

## Part 1: Ranked LLM Use-Cases (by ROI)

### 1. **Match Explanation Generator** (MVP - Phase 1)
| Attribute | Value |
|-----------|-------|
| **Priority** | P0 - Highest ROI |
| **Inputs** | `ProductFeatures` (source + candidate), match score, rejection reasons |
| **Output Schema** | `{ "explanation": string, "confidence": string, "keyFactors": string[] }` |
| **Success Metric** | 90%+ of explanations rated "helpful" by QA reviewers; <500ms p95 latency |
| **Risk Level** | Low - post-hoc enrichment only, doesn't affect matching decisions |
| **Phase** | MVP (Phase 1) |

**Why High ROI:** QA team currently spends significant time understanding why matches were rejected. Human-readable explanations reduce investigation time by 60%+.

---

### 2. **Error Triage Classifier** (MVP - Phase 1)
| Attribute | Value |
|-----------|-------|
| **Priority** | P0 - Immediate operational value |
| **Inputs** | `{ errorType, httpStatus, errorMessage, url, shop, attemptCount }` |
| **Output Schema** | `{ "category": string, "severity": "low"|"medium"|"high"|"critical", "suggestedAction": string, "isTransient": bool }` |
| **Success Metric** | 85%+ classification accuracy vs manual triage; actionable suggestions in 80%+ cases |
| **Risk Level** | Low - classification only, no auto-remediation |
| **Phase** | MVP (Phase 1) |

**Why High ROI:** Ops team manually triages 100s of errors daily. Auto-classification reduces mean-time-to-resolution.

---

### 3. **QA Record Enrichment** (MVP - Phase 1)
| Attribute | Value |
|-----------|-------|
| **Priority** | P1 |
| **Inputs** | `CrawlersQaRecord` (subset: title, outcome, errorType, notes) |
| **Output Schema** | `{ "summary": string, "actionRequired": bool, "category": string }` |
| **Success Metric** | Reduces QA review time by 30%+ per record |
| **Risk Level** | Low - additive fields to QA exports |
| **Phase** | MVP (Phase 1) |

---

### 4. **Persian Title Normalization** (Phase 2)
| Attribute | Value |
|-----------|-------|
| **Priority** | P2 |
| **Inputs** | `{ title: string, brand?: string, knownModels: string[] }` |
| **Output Schema** | `{ "normalizedTitle": string, "extractedBrand": string, "extractedModel": string, "confidence": number }` |
| **Success Metric** | 95%+ accuracy on known test set; handles mixed Persian/English correctly |
| **Risk Level** | Medium - affects search quality but not pricing |
| **Phase** | Phase 2 |

**Considerations:** Persian text with mixed digits (۱۲۳ vs 123), brand aliases (شیائومی = Xiaomi).

---

### 5. **Run Report Summarizer** (Phase 2)
| Attribute | Value |
|-----------|-------|
| **Priority** | P2 |
| **Inputs** | `CrawlRunSummary` + aggregated metrics (success rate, error breakdown, timing) |
| **Output Schema** | `{ "executiveSummary": string, "anomalies": string[], "recommendations": string[] }` |
| **Success Metric** | Summaries deemed useful by ops in 80%+ cases |
| **Risk Level** | Low - reporting only |
| **Phase** | Phase 2 |

---

### 6. **Anomaly Explainer** (Phase 2)
| Attribute | Value |
|-----------|-------|
| **Priority** | P2 |
| **Inputs** | Historical metrics + current deviation (e.g., sudden drop in success rate) |
| **Output Schema** | `{ "likelyExplanation": string, "confidence": string, "investigationSteps": string[] }` |
| **Success Metric** | Correct root cause identification in 60%+ of cases |
| **Risk Level** | Low - suggestions only |
| **Phase** | Phase 2 |

---

### 7. **Feature Extraction Enhancement** (Phase 2+)
| Attribute | Value |
|-----------|-------|
| **Priority** | P3 |
| **Inputs** | Product title + optional metadata dictionary |
| **Output Schema** | `ProductFeatures` JSON (brand, model, variants, storage, ram, network, colors) |
| **Success Metric** | Matches or exceeds Claude extraction quality at 10x lower latency |
| **Risk Level** | Medium - affects matching pipeline if used as primary |
| **Phase** | Phase 2+ (fallback only initially) |

**Note:** Only as fallback when Claude is unavailable, given context limitations of 8B model.

---

### 8. **Search Query Generation** (Phase 3)
| Attribute | Value |
|-----------|-------|
| **Priority** | P3 |
| **Inputs** | `ProductFeatures` + target shop name |
| **Output Schema** | `{ "queries": string[], "strategy": string }` |
| **Success Metric** | Generated queries find correct product in top-3 results 80%+ of time |
| **Risk Level** | Medium - affects discovery but not matching |
| **Phase** | Phase 3 |

---

### 9. **HTML Structure Advisor** (Phase 3)
| Attribute | Value |
|-----------|-------|
| **Priority** | P4 |
| **Inputs** | Sample HTML snippet from new shop (truncated) |
| **Output Schema** | `{ "priceSelector": string, "titleSelector": string, "stockSelector": string, "confidence": number }` |
| **Success Metric** | Correct selector suggestions in 50%+ of cases (human verification required) |
| **Risk Level** | Medium - requires human validation |
| **Phase** | Phase 3 |

---

### 10. **Warranty Term Extractor** (Phase 3)
| Attribute | Value |
|-----------|-------|
| **Priority** | P4 |
| **Inputs** | Product page text (warranty section) |
| **Output Schema** | `{ "warrantyMonths": number, "warrantyType": string, "provider": string }` |
| **Success Metric** | 90%+ accuracy on structured warranty text |
| **Risk Level** | Low - enrichment only |
| **Phase** | Phase 3 |

---

## Part 2: Phased Rollout Plan

### Phase 1: MVP (Weeks 1-2)
**Goal:** Prove value with lowest-risk, highest-impact use-cases.

| Week | Deliverable |
|------|-------------|
| Week 1, Days 1-2 | `IOllamaClient` interface + `OllamaClient` implementation |
| Week 1, Days 3-4 | `LlmEnrichmentBackgroundService` with queue-based processing |
| Week 1, Day 5 | Circuit breaker + health check integration |
| Week 2, Days 1-2 | Match Explanation Generator (first use-case) |
| Week 2, Days 3-4 | Error Triage Classifier |
| Week 2, Day 5 | QA Record Enrichment + Observability |

**MVP Success Criteria:**
- [ ] Ollama client handles 10 req/min sustained
- [ ] Circuit breaker trips correctly on failure
- [ ] Graceful degradation verified (LLM down = system continues)
- [ ] All outputs validated against JSON schema
- [ ] Correlation IDs flow end-to-end

---

### Phase 2: Expansion (Weeks 3-4)
**Goal:** Add higher-value use-cases after MVP validation.

| Week | Deliverable |
|------|-------------|
| Week 3 | Persian Title Normalization |
| Week 3 | Run Report Summarizer |
| Week 4 | Anomaly Explainer |
| Week 4 | Feature Extraction (fallback mode) |

**Phase 2 Entry Criteria:**
- Phase 1 in production for 1+ week
- <5% LLM-related incidents
- Positive feedback from QA/Ops

---

### Phase 3: Advanced (Weeks 5+)
**Goal:** Exploratory use-cases with higher risk tolerance.

- Search Query Generation
- HTML Structure Advisor
- Warranty Term Extractor

---

### Stop Lines (Abort Criteria)
**Immediately halt expansion if:**
1. LLM latency p95 exceeds 5 seconds consistently
2. JSON parse failure rate exceeds 10%
3. Circuit breaker opens more than 3x per hour
4. Any LLM output influences pricing or publish decisions (constraint violation)
5. Memory usage exceeds 2GB baseline increase
6. Ops reports false/harmful suggestions in triage

---

## Part 3: Architecture Pattern

### Component Overview

```
┌─────────────────────────────────────────────────────────────────┐
│                     VWare.Crawler.Service                       │
│                                                                 │
│  ┌──────────────────┐    ┌────────────────────────────────┐   │
│  │  CrawlPipeline   │───>│  ILlmEnrichmentQueue           │   │
│  └──────────────────┘    │  (ConcurrentQueue<EnrichReq>)  │   │
│                          └───────────────┬────────────────┘   │
│                                          │                     │
│  ┌──────────────────────────────────────│─────────────────┐   │
│  │         LlmEnrichmentBackgroundService                 │   │
│  │                                       ▼                 │   │
│  │  ┌──────────────┐   ┌──────────────────────────────┐   │   │
│  │  │ CircuitBreaker│<──│ IOllamaClient                │   │   │
│  │  └──────────────┘   │  - SendChatAsync()           │   │   │
│  │         │           │  - HealthCheckAsync()        │   │   │
│  │         │           └──────────────────────────────┘   │   │
│  │         │                        │                      │   │
│  │         │                        ▼                      │   │
│  │  ┌──────────────┐   ┌──────────────────────────────┐   │   │
│  │  │ HealthMonitor│   │  Ollama API                  │   │   │
│  │  └──────────────┘   │  http://127.0.0.1:11434      │   │   │
│  │                     └──────────────────────────────┘   │   │
│  └─────────────────────────────────────────────────────────┘   │
│                                                                 │
│  ┌──────────────────┐   ┌──────────────────────────────────┐   │
│  │ PromptTemplates  │   │ JsonSchemaValidator              │   │
│  │ (versioned)      │   │ (per use-case schema)            │   │
│  └──────────────────┘   └──────────────────────────────────┘   │
└─────────────────────────────────────────────────────────────────┘
```

### Key Design Decisions

1. **Queue-Based Decoupling:** CrawlPipeline enqueues enrichment requests; background service processes asynchronously. Never blocks crawl.

2. **Circuit Breaker:** Polly-based, trips after 5 consecutive failures, half-open after 30s.

3. **Graceful Degradation:** If `IOllamaClient.IsAvailable == false` or circuit open, enrichment is skipped silently.

4. **JSON-Only Outputs:** All prompts request JSON; all responses validated against schemas.

5. **No Raw Prompts in Logs:** Only log prompt template ID + input hash unless `DebugPrompts=true`.

---

### Folder Structure

```
Client/VWare.Crawler.Service/
├── Core/
│   ├── AI/
│   │   ├── IClaudeClient.cs          (existing)
│   │   ├── ClaudeClient.cs           (existing)
│   │   ├── IOllamaClient.cs          (NEW)
│   │   ├── OllamaClient.cs           (NEW)
│   │   └── Ollama/
│   │       ├── OllamaChatRequest.cs  (NEW - DTO)
│   │       ├── OllamaChatResponse.cs (NEW - DTO)
│   │       └── OllamaHealthStatus.cs (NEW - DTO)
│   ├── Enrichment/
│   │   ├── ILlmEnrichmentQueue.cs    (NEW)
│   │   ├── LlmEnrichmentQueue.cs     (NEW)
│   │   ├── EnrichmentRequest.cs      (NEW - discriminated union)
│   │   ├── EnrichmentResult.cs       (NEW)
│   │   └── Handlers/
│   │       ├── IEnrichmentHandler.cs         (NEW)
│   │       ├── MatchExplanationHandler.cs    (NEW)
│   │       ├── ErrorTriageHandler.cs         (NEW)
│   │       └── QaRecordEnrichmentHandler.cs  (NEW)
├── Configuration/
│   ├── OllamaOptions.cs              (NEW)
│   └── LlmEnrichmentOptions.cs       (NEW)
├── Infrastructure/
│   ├── LlmEnrichmentBackgroundService.cs (NEW)
│   ├── OllamaCircuitBreaker.cs       (NEW)
│   └── OllamaHealthCheck.cs          (NEW)
├── Prompts/
│   ├── match-explanation.v1.txt      (NEW)
│   ├── error-triage.v1.txt           (NEW)
│   ├── qa-enrichment.v1.txt          (NEW)
│   └── persian-normalize.v1.txt      (NEW)
```

---

## Part 4: Ollama API Contract

### Endpoint
```
POST http://127.0.0.1:11434/api/chat
Content-Type: application/json
```

### Request Schema
```json
{
  "model": "qwen3:8b",
  "messages": [
    {
      "role": "user",
      "content": "..."
    }
  ],
  "format": "json",
  "stream": false,
  "options": {
    "temperature": 0.3,
    "num_predict": 512
  }
}
```

### Response Schema
```json
{
  "model": "qwen3:8b",
  "created_at": "2025-01-26T12:00:00Z",
  "message": {
    "role": "assistant",
    "content": "{\"key\": \"value\"}"
  },
  "thinking": "...",
  "done": true,
  "total_duration": 1234567890,
  "load_duration": 123456789,
  "prompt_eval_count": 100,
  "prompt_eval_duration": 123456789,
  "eval_count": 50,
  "eval_duration": 987654321
}
```

**Critical:** We ONLY consume `message.content`. The `thinking` field MUST be ignored.

### Example Request/Response

**Request:**
```json
{
  "model": "qwen3:8b",
  "messages": [
    {
      "role": "user",
      "content": "Classify this crawl error and suggest an action.\n\nError: HttpRequestException\nHTTP Status: 429\nMessage: Too Many Requests\nShop: digikala\nURL: https://digikala.com/product/123\nAttempts: 3/5\n\nRespond with JSON only:\n{\"category\": string, \"severity\": \"low\"|\"medium\"|\"high\"|\"critical\", \"suggestedAction\": string, \"isTransient\": bool}"
    }
  ],
  "format": "json",
  "stream": false,
  "options": {
    "temperature": 0.2,
    "num_predict": 256
  }
}
```

**Response:**
```json
{
  "model": "qwen3:8b",
  "message": {
    "role": "assistant",
    "content": "{\"category\": \"rate_limiting\", \"severity\": \"medium\", \"suggestedAction\": \"Increase delay between requests to digikala. Consider exponential backoff.\", \"isTransient\": true}"
  },
  "done": true
}
```

---

## Part 5: Prompt Templates (Versioned)

### Template: `match-explanation.v1.txt`
```
You are analyzing a product matching result for an Iranian e-commerce crawler.

SOURCE PRODUCT:
- Title: {{sourceTitle}}
- Brand: {{sourceBrand}}
- Model: {{sourceModel}}
- Storage: {{sourceStorage}}GB
- RAM: {{sourceRam}}GB

CANDIDATE PRODUCT:
- Title: {{candidateTitle}}
- Brand: {{candidateBrand}}
- Model: {{candidateModel}}
- Storage: {{candidateStorage}}GB
- RAM: {{candidateRam}}GB

MATCH RESULT:
- Score: {{score}}/10
- Passes Hard Checks: {{passesHardChecks}}
- Rejection Reasons: {{rejectionReasons}}

Explain this match result in plain Persian/English for a QA reviewer.
Respond with JSON only:
{
  "explanation": "1-2 sentence explanation in Persian",
  "confidence": "high" | "medium" | "low",
  "keyFactors": ["factor1", "factor2"]
}
```

### Template: `error-triage.v1.txt`
```
Classify this crawler error and suggest an action.

Error Type: {{errorType}}
HTTP Status: {{httpStatus}}
Message: {{errorMessage}}
Shop: {{shop}}
URL: {{url}}
Attempt: {{attemptNo}}/{{maxAttempts}}
Duration: {{durationMs}}ms

Categories: rate_limiting, network_error, parse_failure, blocked, timeout, server_error, unknown

Respond with JSON only:
{
  "category": "string",
  "severity": "low" | "medium" | "high" | "critical",
  "suggestedAction": "specific actionable suggestion",
  "isTransient": true | false
}
```

### Template: `qa-enrichment.v1.txt`
```
Summarize this QA record for quick review.

Title: {{title}}
Shop: {{shop}}
Outcome: {{outcome}}
Error: {{errorType}}
HTTP Status: {{httpStatus}}
Notes: {{notes}}

Respond with JSON only:
{
  "summary": "1 sentence summary",
  "actionRequired": true | false,
  "category": "success" | "transient_error" | "persistent_error" | "investigation_needed"
}
```

### Template: `persian-normalize.v1.txt`
```
Normalize this Persian/English product title.

Title: {{title}}
Known Brands: {{knownBrands}}
Known Models: {{knownModels}}

Rules:
- Convert Persian digits (۱۲۳) to English (123)
- Map Persian brand names (شیائومی→Xiaomi, سامسونگ→Samsung)
- Extract brand and model separately
- Remove marketing fluff

Respond with JSON only:
{
  "normalizedTitle": "clean title",
  "extractedBrand": "brand or null",
  "extractedModel": "model or null",
  "confidence": 0.0-1.0
}
```

---

## Part 6: Implementation DTOs

### OllamaOptions.cs
```csharp
namespace VWare.Crawler.Service.Configuration;

public sealed class OllamaOptions
{
    public const string SectionName = "Ollama";

    public bool Enabled { get; set; } = false;

    public string BaseUrl { get; set; } = "http://127.0.0.1:11434";

    public string Model { get; set; } = "qwen3:8b";

    public int MaxTokens { get; set; } = 512;

    public double Temperature { get; set; } = 0.3;

    public int TimeoutSeconds { get; set; } = 30;

    public int MaxRetries { get; set; } = 2;

    public int CircuitBreakerThreshold { get; set; } = 5;

    public int CircuitBreakerDurationSeconds { get; set; } = 30;

    public bool DebugPrompts { get; set; } = false;
}
```

### LlmEnrichmentOptions.cs
```csharp
namespace VWare.Crawler.Service.Configuration;

public sealed class LlmEnrichmentOptions
{
    public const string SectionName = "LlmEnrichment";

    public bool Enabled { get; set; } = false;

    public int QueueCapacity { get; set; } = 1000;

    public int BatchSize { get; set; } = 10;

    public int ProcessingIntervalMs { get; set; } = 100;

    public int MaxConcurrentRequests { get; set; } = 3;

    public bool EnableMatchExplanation { get; set; } = true;

    public bool EnableErrorTriage { get; set; } = true;

    public bool EnableQaEnrichment { get; set; } = true;

    public double DebugSampleRate { get; set; } = 0.01;
}
```

### OllamaChatRequest.cs
```csharp
using System.Text.Json.Serialization;

namespace VWare.Crawler.Service.Core.AI.Ollama;

public sealed record OllamaChatRequest
{
    [JsonPropertyName("model")]
    public required string Model { get; init; }

    [JsonPropertyName("messages")]
    public required IReadOnlyList<OllamaChatMessage> Messages { get; init; }

    [JsonPropertyName("format")]
    public string Format { get; init; } = "json";

    [JsonPropertyName("stream")]
    public bool Stream { get; init; } = false;

    [JsonPropertyName("options")]
    public OllamaChatOptions? Options { get; init; }
}

public sealed record OllamaChatMessage
{
    [JsonPropertyName("role")]
    public required string Role { get; init; }

    [JsonPropertyName("content")]
    public required string Content { get; init; }
}

public sealed record OllamaChatOptions
{
    [JsonPropertyName("temperature")]
    public double? Temperature { get; init; }

    [JsonPropertyName("num_predict")]
    public int? NumPredict { get; init; }
}
```

### OllamaChatResponse.cs
```csharp
using System.Text.Json.Serialization;

namespace VWare.Crawler.Service.Core.AI.Ollama;

public sealed record OllamaChatResponse
{
    [JsonPropertyName("model")]
    public string Model { get; init; } = string.Empty;

    [JsonPropertyName("created_at")]
    public string CreatedAt { get; init; } = string.Empty;

    [JsonPropertyName("message")]
    public OllamaChatMessage? Message { get; init; }

    /// <summary>
    /// MUST BE IGNORED - contains reasoning trace, not used.
    /// </summary>
    [JsonPropertyName("thinking")]
    public string? Thinking { get; init; }

    [JsonPropertyName("done")]
    public bool Done { get; init; }

    [JsonPropertyName("total_duration")]
    public long TotalDurationNs { get; init; }

    [JsonPropertyName("prompt_eval_count")]
    public int PromptEvalCount { get; init; }

    [JsonPropertyName("eval_count")]
    public int EvalCount { get; init; }
}
```

### EnrichmentRequest.cs
```csharp
namespace VWare.Crawler.Service.Core.Enrichment;

public abstract record EnrichmentRequest
{
    public required string CorrelationId { get; init; }
    public DateTimeOffset EnqueuedAtUtc { get; init; } = DateTimeOffset.UtcNow;
}

public sealed record MatchExplanationRequest : EnrichmentRequest
{
    public required ProductFeatures SourceFeatures { get; init; }
    public required ProductFeatures CandidateFeatures { get; init; }
    public required double Score { get; init; }
    public required bool PassesHardChecks { get; init; }
    public required IReadOnlyList<string> RejectionReasons { get; init; }
    public Action<MatchExplanationResult>? OnCompleted { get; init; }
}

public sealed record ErrorTriageRequest : EnrichmentRequest
{
    public required string ErrorType { get; init; }
    public int? HttpStatus { get; init; }
    public required string ErrorMessage { get; init; }
    public required string Shop { get; init; }
    public required string Url { get; init; }
    public required int AttemptNo { get; init; }
    public required int MaxAttempts { get; init; }
    public long? DurationMs { get; init; }
    public Action<ErrorTriageResult>? OnCompleted { get; init; }
}

public sealed record QaEnrichmentRequest : EnrichmentRequest
{
    public required string Title { get; init; }
    public required string Shop { get; init; }
    public required string Outcome { get; init; }
    public string? ErrorType { get; init; }
    public int? HttpStatus { get; init; }
    public string? Notes { get; init; }
    public Action<QaEnrichmentResult>? OnCompleted { get; init; }
}
```

### EnrichmentResult.cs
```csharp
namespace VWare.Crawler.Service.Core.Enrichment;

public abstract record EnrichmentResult
{
    public required string CorrelationId { get; init; }
    public required bool Success { get; init; }
    public string? Error { get; init; }
    public long LatencyMs { get; init; }
}

public sealed record MatchExplanationResult : EnrichmentResult
{
    public string? Explanation { get; init; }
    public string? Confidence { get; init; }
    public IReadOnlyList<string> KeyFactors { get; init; } = [];
}

public sealed record ErrorTriageResult : EnrichmentResult
{
    public string? Category { get; init; }
    public string? Severity { get; init; }
    public string? SuggestedAction { get; init; }
    public bool? IsTransient { get; init; }
}

public sealed record QaEnrichmentResult : EnrichmentResult
{
    public string? Summary { get; init; }
    public bool? ActionRequired { get; init; }
    public string? Category { get; init; }
}
```

### JSON Schema Validation Strategy

```csharp
namespace VWare.Crawler.Service.Core.Enrichment;

public static class EnrichmentSchemas
{
    public static readonly JsonSchema MatchExplanation = new()
    {
        RequiredProperties = ["explanation", "confidence", "keyFactors"],
        PropertyTypes = new()
        {
            ["explanation"] = JsonValueKind.String,
            ["confidence"] = JsonValueKind.String,
            ["keyFactors"] = JsonValueKind.Array
        },
        AllowedValues = new()
        {
            ["confidence"] = ["high", "medium", "low"]
        }
    };

    public static readonly JsonSchema ErrorTriage = new()
    {
        RequiredProperties = ["category", "severity", "suggestedAction", "isTransient"],
        PropertyTypes = new()
        {
            ["category"] = JsonValueKind.String,
            ["severity"] = JsonValueKind.String,
            ["suggestedAction"] = JsonValueKind.String,
            ["isTransient"] = JsonValueKind.True // or False
        },
        AllowedValues = new()
        {
            ["severity"] = ["low", "medium", "high", "critical"]
        }
    };

    // ... additional schemas
}

public record JsonSchema
{
    public required string[] RequiredProperties { get; init; }
    public required Dictionary<string, JsonValueKind> PropertyTypes { get; init; }
    public Dictionary<string, string[]>? AllowedValues { get; init; }
}
```

---

## Part 7: Observability Plan

### Structured Log Fields

```csharp
// Standard fields for all LLM operations
public static class LlmLogFields
{
    public const string CorrelationId = "LlmCorrelationId";
    public const string RequestType = "LlmRequestType";      // MatchExplanation, ErrorTriage, etc.
    public const string Model = "LlmModel";                   // qwen3:8b
    public const string PromptVersion = "LlmPromptVersion";   // v1, v2, etc.
    public const string LatencyMs = "LlmLatencyMs";
    public const string TokensIn = "LlmTokensIn";
    public const string TokensOut = "LlmTokensOut";
    public const string Success = "LlmSuccess";
    public const string ErrorType = "LlmErrorType";           // timeout, parse_failure, circuit_open
    public const string QueueDepth = "LlmQueueDepth";
    public const string CircuitState = "LlmCircuitState";     // closed, open, half_open
}
```

### Logging Examples

```csharp
// Request enqueued
_logger.LogDebug(
    "LlmEnqueue type={RequestType} correlationId={CorrelationId} queueDepth={QueueDepth}",
    "MatchExplanation", correlationId, _queue.Count);

// Request completed
_logger.LogInformation(
    "LlmComplete type={RequestType} correlationId={CorrelationId} success={Success} latencyMs={LatencyMs} tokensIn={TokensIn} tokensOut={TokensOut}",
    "MatchExplanation", correlationId, true, 450, 120, 85);

// Request failed
_logger.LogWarning(
    "LlmFailed type={RequestType} correlationId={CorrelationId} error={ErrorType} message={ErrorMessage}",
    "ErrorTriage", correlationId, "parse_failure", "Invalid JSON structure");

// Circuit breaker state change
_logger.LogWarning(
    "LlmCircuitStateChange previousState={PreviousState} newState={NewState} reason={Reason}",
    "closed", "open", "5 consecutive failures");
```

### Metrics to Track

| Metric | Type | Labels | Purpose |
|--------|------|--------|---------|
| `llm_requests_total` | Counter | `type`, `success` | Total requests by type and outcome |
| `llm_request_duration_ms` | Histogram | `type` | Latency distribution |
| `llm_queue_depth` | Gauge | - | Current queue size |
| `llm_circuit_state` | Gauge | - | 0=closed, 1=half-open, 2=open |
| `llm_tokens_total` | Counter | `direction` (in/out) | Token consumption |
| `llm_parse_failures` | Counter | `type` | JSON parse failures |
| `llm_graceful_skips` | Counter | `reason` | Requests skipped (circuit open, queue full) |

### Debug Sampling Strategy

```csharp
public sealed class LlmDebugSampler
{
    private readonly double _sampleRate;
    private readonly Random _random = new();

    public bool ShouldLogFullPrompt()
    {
        // Only sample 1% by default to avoid log bloat
        return _random.NextDouble() < _sampleRate;
    }

    public void LogIfSampled(ILogger logger, string prompt, string response, string correlationId)
    {
        if (ShouldLogFullPrompt())
        {
            logger.LogDebug(
                "LlmDebugSample correlationId={CorrelationId} prompt={Prompt} response={Response}",
                correlationId,
                TruncateForLog(prompt, 500),
                TruncateForLog(response, 500));
        }
    }
}
```

### Health Check Integration

```csharp
public class OllamaHealthCheck : IHealthCheck
{
    private readonly IOllamaClient _client;

    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var isHealthy = await _client.HealthCheckAsync(cancellationToken);

            return isHealthy
                ? HealthCheckResult.Healthy("Ollama is responsive")
                : HealthCheckResult.Degraded("Ollama not responding");
        }
        catch (Exception ex)
        {
            return HealthCheckResult.Unhealthy("Ollama health check failed", ex);
        }
    }
}
```

---

## Part 8: IOllamaClient Interface

```csharp
namespace VWare.Crawler.Service.Core.AI;

public interface IOllamaClient
{
    /// <summary>
    /// Whether the Ollama service is configured and potentially available.
    /// Does not guarantee the service is actually reachable.
    /// </summary>
    bool IsConfigured { get; }

    /// <summary>
    /// Whether the circuit breaker is currently allowing requests.
    /// </summary>
    bool IsAvailable { get; }

    /// <summary>
    /// Send a chat completion request to Ollama.
    /// </summary>
    /// <param name="prompt">The user prompt to send.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The response content (JSON string from message.content).</returns>
    /// <exception cref="OllamaUnavailableException">When circuit is open or service unreachable.</exception>
    /// <exception cref="OllamaTimeoutException">When request times out.</exception>
    Task<string> SendChatAsync(
        string prompt,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Send a chat completion request with custom options.
    /// </summary>
    Task<string> SendChatAsync(
        string prompt,
        double? temperature,
        int? maxTokens,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Check if Ollama service is reachable.
    /// </summary>
    Task<bool> HealthCheckAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Get current circuit breaker state for diagnostics.
    /// </summary>
    CircuitState GetCircuitState();
}

public enum CircuitState
{
    Closed,
    Open,
    HalfOpen
}
```

---

## Part 9: appsettings.json Configuration Block

```json
{
  "Ollama": {
    "Enabled": true,
    "BaseUrl": "http://127.0.0.1:11434",
    "Model": "qwen3:8b",
    "MaxTokens": 512,
    "Temperature": 0.3,
    "TimeoutSeconds": 30,
    "MaxRetries": 2,
    "CircuitBreakerThreshold": 5,
    "CircuitBreakerDurationSeconds": 30,
    "DebugPrompts": false
  },
  "LlmEnrichment": {
    "Enabled": true,
    "QueueCapacity": 1000,
    "BatchSize": 10,
    "ProcessingIntervalMs": 100,
    "MaxConcurrentRequests": 3,
    "EnableMatchExplanation": true,
    "EnableErrorTriage": true,
    "EnableQaEnrichment": true,
    "DebugSampleRate": 0.01
  }
}
```

---

## Part 10: DI Registration (Program.cs additions)

```csharp
// In ConfigureServices section:

// Ollama configuration
services.Configure<OllamaOptions>(configuration.GetSection(OllamaOptions.SectionName));
services.Configure<LlmEnrichmentOptions>(configuration.GetSection(LlmEnrichmentOptions.SectionName));

// Ollama HTTP client with resilience
services.AddHttpClient("OllamaClient", (sp, client) =>
{
    var options = sp.GetRequiredService<IOptions<OllamaOptions>>().Value;
    client.BaseAddress = new Uri(options.BaseUrl);
    client.Timeout = TimeSpan.FromSeconds(options.TimeoutSeconds);
    client.DefaultRequestHeaders.Add("Accept", "application/json");
})
.ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler
{
    PooledConnectionLifetime = TimeSpan.FromMinutes(5),
    MaxConnectionsPerServer = 5
});

// Core services
services.AddSingleton<IOllamaClient, OllamaClient>();
services.AddSingleton<ILlmEnrichmentQueue, LlmEnrichmentQueue>();

// Enrichment handlers
services.AddSingleton<IEnrichmentHandler, MatchExplanationHandler>();
services.AddSingleton<IEnrichmentHandler, ErrorTriageHandler>();
services.AddSingleton<IEnrichmentHandler, QaEnrichmentHandler>();

// Background service (only if enabled)
var enrichmentOptions = configuration
    .GetSection(LlmEnrichmentOptions.SectionName)
    .Get<LlmEnrichmentOptions>();

if (enrichmentOptions?.Enabled == true)
{
    services.AddHostedService<LlmEnrichmentBackgroundService>();
}

// Health check
services.AddHealthChecks()
    .AddCheck<OllamaHealthCheck>("ollama", tags: new[] { "llm", "local" });
```

---

## Appendix A: Risk Assessment Matrix

| Risk | Impact | Probability | Mitigation |
|------|--------|-------------|------------|
| Ollama unavailable | Medium | Medium | Circuit breaker + graceful degradation |
| JSON parse failures | Low | Low | Schema validation + retry with simplified prompt |
| High latency spikes | Low | Medium | Timeout + queue depth limits |
| Memory pressure (8B model) | Medium | Low | Monitor baseline; cap concurrent requests |
| Incorrect triage suggestions | Low | Medium | Mark as "suggested"; human verification |
| Prompt injection via titles | Low | Low | Structured input only; no raw HTML |

## Appendix B: Testing Strategy

1. **Unit Tests:**
   - JSON schema validation
   - Prompt template rendering
   - Response parsing

2. **Integration Tests:**
   - Ollama mock server
   - Circuit breaker behavior
   - Queue overflow handling

3. **Smoke Tests:**
   - Live Ollama connection
   - Sample prompts for each use-case
   - Latency baseline measurement

---

## Next Steps

1. [ ] Review and approve this plan
2. [ ] Create feature branch: `feature/ollama-integration`
3. [ ] Implement `IOllamaClient` + `OllamaClient`
4. [ ] Add integration tests with Ollama mock
5. [ ] Implement MVP use-cases (Match Explanation, Error Triage, QA Enrichment)
6. [ ] Deploy to staging with feature flag
7. [ ] Collect metrics for 1 week
8. [ ] Expand to Phase 2 if success criteria met
