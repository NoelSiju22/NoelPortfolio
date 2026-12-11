namespace Portfolio.Models;

public sealed record StartConversationRequest(string Name);
public sealed record SendMessageRequest(string Body);
public sealed record ChatMessageResponse(string Sender, string Body, DateTime CreatedAtUtc);
public sealed record VisitorConversationResponse(string VisitorName, IReadOnlyList<ChatMessageResponse> Messages);

public sealed class OwnerLoginViewModel
{
    public string Email { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
    public string? Error { get; set; }
}

public sealed class OwnerInboxViewModel
{
    public IReadOnlyList<ConversationSummaryViewModel> Conversations { get; set; } = [];
    public Guid? SelectedConversationId { get; set; }
    public string? SelectedVisitorName { get; set; }
    public IReadOnlyList<ChatMessageResponse> Messages { get; set; } = [];
}

public sealed record ConversationSummaryViewModel(Guid Id, string VisitorName, DateTime LastMessageAtUtc);
