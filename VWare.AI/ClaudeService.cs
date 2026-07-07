using Anthropic;
using Anthropic.Core;
using Anthropic.Models.Messages;
using Microsoft.Extensions.Options;

namespace VWare.AI;

public class ClaudeService : IClaudeService
{
    private readonly AnthropicClient _client;
    private readonly AnthropicOptions _options;

    public ClaudeService(IOptions<AnthropicOptions> options)
    {
        _options = options.Value;

        // Create client - uses ANTHROPIC_API_KEY env var by default
        // If ApiKey is provided in options, use ClientOptions to configure it
        if (string.IsNullOrEmpty(_options.ApiKey))
        {
            _client = new AnthropicClient();
        }
        else
        {
            var clientOptions = new ClientOptions
            {
                ApiKey = _options.ApiKey
            };
            _client = new AnthropicClient(clientOptions);
        }
    }

    public async Task<string> CompleteAsync(string prompt, CancellationToken cancellationToken = default)
    {
        return await CompleteAsync(string.Empty, prompt, cancellationToken);
    }

    public async Task<string> CompleteAsync(string systemPrompt, string userPrompt, CancellationToken cancellationToken = default)
    {
        var messages = new List<ChatMessage> { ChatMessage.User(userPrompt) };
        return await CompleteAsync(systemPrompt, messages, cancellationToken);
    }

    public async Task<string> CompleteAsync(string systemPrompt, IEnumerable<ChatMessage> messages, CancellationToken cancellationToken = default)
    {
        var anthropicMessages = messages.Select(m => new MessageParam
        {
            Role = m.Role == "user" ? Role.User : Role.Assistant,
            Content = m.Content
        }).ToArray();

        MessageCreateParams parameters;

        if (string.IsNullOrEmpty(systemPrompt))
        {
            parameters = new MessageCreateParams
            {
                Model = _options.DefaultModel,
                MaxTokens = _options.MaxTokens,
                Messages = anthropicMessages
            };
        }
        else
        {
            parameters = new MessageCreateParams
            {
                Model = _options.DefaultModel,
                MaxTokens = _options.MaxTokens,
                Messages = anthropicMessages,
                System = systemPrompt
            };
        }

        var response = await _client.Messages.Create(parameters, cancellationToken);

        // Extract text from response content
        if (response.Content is { Count: > 0 })
        {
            var content = response.Content[0];
            return content.ToString() ?? string.Empty;
        }

        return string.Empty;
    }
}
