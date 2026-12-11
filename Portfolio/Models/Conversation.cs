namespace Portfolio.Models;

public sealed class Conversation
{
    public Guid Id { get; set; }
    public string VisitorName { get; set; } = string.Empty;
    public string AccessTokenHash { get; set; } = string.Empty;
    public DateTime CreatedAtUtc { get; set; }
    public DateTime LastMessageAtUtc { get; set; }
    public List<ChatMessage> Messages { get; set; } = [];
}
