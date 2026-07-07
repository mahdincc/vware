# GapGPT Available Models

Reference for all models available through the GapGPT API proxy (`api.gapgpt.app/v1`, fallback: `api.gapapi.com/v1`).

## LLM Models

| Model Name | Model ID | Use Case |
|---|---|---|
| Anthropic Claude Opus 4.5 | `claude-opus-4-5-20251101` | Complex reasoning, analysis, high-quality output |
| Anthropic Claude Sonnet 4.5 | `claude-sonnet-4-5-20250929` | Balanced speed/quality, primary matcher model |
| OpenAI GPT 5.2 | `gpt-5.2` | General-purpose, completions |
| OpenAI GPT 5.2 Chat | `gpt-5.2-chat-latest` | Chat-optimized |
| Google Gemini 2.5 Flash | `gemini-2.5-flash` | Fast, cost-effective |
| Grok 3 Fast | `grok-3-fast` | Fast inference |

## Embedding Models

| Model Name | Model ID | Use Case |
|---|---|---|
| Google Gemini Embedding 001 | `gemini-embedding-001` | Text embeddings, semantic search |
| OpenAI Text Embedding 3 Large | `text-embedding-3-large` | High-quality text embeddings |

## Image Models

| Model Name | Model ID | Use Case |
|---|---|---|
| OpenAI GPT Image 1 | `gpt-image-1` | Image generation (OpenAI) |
| Google Imagen 4.0 Ultra | `imagen-4.0-ultra-generate-001` | Image generation (Google) |

## Audio Models

| Model Name | Model ID | Use Case |
|---|---|---|
| OpenAI Whisper 1 | `whisper-1` | Speech-to-text |
| OpenAI TTS 1 | `tts-1` | Text-to-speech (standard) |
| OpenAI TTS 1 HD | `tts-1-hd` | Text-to-speech (high definition) |

## Current Usage in VWare

| Service | Model ID | Purpose |
|---|---|---|
| ClaudeClient (primary matcher) | `claude-sonnet-4-5-20250929` | Feature extraction, product comparison, search query generation |
| GapGptMatchValidator | `claude-3-5-haiku-20241022` | Secondary match validation |
| CrawlersQA | `claude-3-5-haiku-20241022` | QA analysis |
