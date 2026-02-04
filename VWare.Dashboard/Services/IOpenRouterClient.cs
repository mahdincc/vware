namespace VWare.Dashboard.Services;

public interface IOpenRouterClient
{
    bool IsAvailable { get; }
    Task<string> ChatAsync(string userMessage, List<ChatMessage>? history = null, CancellationToken cancellationToken = default);
}

public record ChatMessage(string Role, string Content);
