namespace VWare.AI;

public interface IClaudeService
{
    Task<string> CompleteAsync(string prompt, CancellationToken cancellationToken = default);
    Task<string> CompleteAsync(string systemPrompt, string userPrompt, CancellationToken cancellationToken = default);
    Task<string> CompleteAsync(string systemPrompt, IEnumerable<ChatMessage> messages, CancellationToken cancellationToken = default);
}

public record ChatMessage(string Role, string Content)
{
    public static ChatMessage User(string content) => new("user", content);
    public static ChatMessage Assistant(string content) => new("assistant", content);
}
