using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.WebUtilities;
using Portfolio.Data;
using Portfolio.Models;
using Portfolio.Services;

namespace Portfolio.Controllers;

[ApiController]
[Route("api/chat")]
public sealed class ChatController(
    PortfolioDbContext db,
    MessageEmailService emailService,
    IWebHostEnvironment environment) : ControllerBase
{
    private const string VisitorCookieName = "portfolio_chat";

    [HttpGet("current")]
    public async Task<IActionResult> Current(CancellationToken cancellationToken)
    {
        var conversation = await FindVisitorConversationAsync(cancellationToken);
        if (conversation is null)
            return NoContent();

        return Ok(await CreateResponseAsync(conversation, cancellationToken));
    }

    [HttpPost("start")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Start(StartConversationRequest request, CancellationToken cancellationToken)
    {
        var existing = await FindVisitorConversationAsync(cancellationToken);
        if (existing is not null)
            return Ok(await CreateResponseAsync(existing, cancellationToken));

        var name = request.Name?.Trim();
        if (string.IsNullOrWhiteSpace(name) || name.Length > 80 || name.Any(character => char.IsControl(character)))
            return BadRequest(new { error = "Enter a name using 1 to 80 characters." });

        var token = WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(32));
        var now = DateTime.UtcNow;
        var conversation = new Conversation
        {
            Id = Guid.NewGuid(),
            VisitorName = name,
            AccessTokenHash = HashToken(token),
            CreatedAtUtc = now,
            LastMessageAtUtc = now
        };

        db.Conversations.Add(conversation);
        await db.SaveChangesAsync(cancellationToken);

        Response.Cookies.Append(VisitorCookieName, token, new CookieOptions
        {
            HttpOnly = true,
            Secure = !environment.IsDevelopment() || Request.IsHttps,
            SameSite = SameSiteMode.Strict,
            IsEssential = true,
            MaxAge = TimeSpan.FromDays(180),
            Path = "/api/chat"
        });

        return Ok(await CreateResponseAsync(conversation, cancellationToken));
    }

    [HttpGet("messages")]
    public async Task<IActionResult> Messages(CancellationToken cancellationToken)
    {
        var conversation = await FindVisitorConversationAsync(cancellationToken);
        if (conversation is null)
            return Unauthorized();

        return Ok(await CreateResponseAsync(conversation, cancellationToken));
    }

    [HttpPost("messages")]
    [ValidateAntiForgeryToken]
    [EnableRateLimiting("chat-send")]
    public async Task<IActionResult> SendMessage(SendMessageRequest request, CancellationToken cancellationToken)
    {
        var conversation = await FindVisitorConversationAsync(cancellationToken);
        if (conversation is null)
            return Unauthorized();

        var body = request.Body?.Trim();
        if (string.IsNullOrWhiteSpace(body) || body.Length > 2000)
            return BadRequest(new { error = "Messages must contain 1 to 2,000 characters." });

        var message = new ChatMessage
        {
            ConversationId = conversation.Id,
            Sender = "visitor",
            Body = body,
            CreatedAtUtc = DateTime.UtcNow
        };
        conversation.LastMessageAtUtc = message.CreatedAtUtc;
        db.Messages.Add(message);
        await db.SaveChangesAsync(cancellationToken);

        await emailService.NotifyOwnerAsync(conversation, message, cancellationToken);
        return Ok(new ChatMessageResponse(message.Sender, message.Body, message.CreatedAtUtc));
    }

    private async Task<Conversation?> FindVisitorConversationAsync(CancellationToken cancellationToken)
    {
        var token = Request.Cookies[VisitorCookieName];
        if (string.IsNullOrWhiteSpace(token))
            return null;

        var tokenHash = HashToken(token);
        return await db.Conversations
            .SingleOrDefaultAsync(x => x.AccessTokenHash == tokenHash, cancellationToken);
    }

    private async Task<VisitorConversationResponse> CreateResponseAsync(
        Conversation conversation,
        CancellationToken cancellationToken)
    {
        var messages = await db.Messages
            .AsNoTracking()
            .Where(x => x.ConversationId == conversation.Id)
            .OrderByDescending(x => x.Id)
            .Take(100)
            .OrderBy(x => x.Id)
            .Select(x => new ChatMessageResponse(x.Sender, x.Body, x.CreatedAtUtc))
            .ToListAsync(cancellationToken);

        return new VisitorConversationResponse(conversation.VisitorName, messages);
    }

    private static string HashToken(string token) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
}
