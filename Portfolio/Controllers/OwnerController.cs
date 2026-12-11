using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Portfolio.Data;
using Portfolio.Models;
using Portfolio.Services;

namespace Portfolio.Controllers;

[Route("owner")]
public sealed class OwnerController(
    PortfolioDbContext db,
    IOptions<OwnerSettings> ownerSettings) : Controller
{
    private readonly OwnerSettings _owner = ownerSettings.Value;

    [HttpGet("login")]
    public IActionResult Login() => View(new OwnerLoginViewModel { Email = _owner.Email });

    [HttpPost("login")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(OwnerLoginViewModel model)
    {
        var suppliedEmail = model.Email?.Trim() ?? string.Empty;
        var emailMatches = string.Equals(suppliedEmail, _owner.Email, StringComparison.OrdinalIgnoreCase);
        var configuredPassword = _owner.Password;
        var passwordMatches = false;

        if (!string.IsNullOrWhiteSpace(configuredPassword) && !string.IsNullOrEmpty(model.Password))
        {
            var suppliedHash = SHA256.HashData(Encoding.UTF8.GetBytes(model.Password));
            var configuredHash = SHA256.HashData(Encoding.UTF8.GetBytes(configuredPassword));
            passwordMatches = CryptographicOperations.FixedTimeEquals(suppliedHash, configuredHash);
        }

        if (!emailMatches || !passwordMatches)
        {
            model.Error = "The email or password was incorrect.";
            model.Password = string.Empty;
            return View(model);
        }

        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, _owner.Email),
            new Claim(ClaimTypes.Name, _owner.Email),
            new Claim(ClaimTypes.Role, "Owner")
        };
        var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
        await HttpContext.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            new ClaimsPrincipal(identity),
            new AuthenticationProperties
            {
                IsPersistent = true,
                ExpiresUtc = DateTimeOffset.UtcNow.AddHours(8)
            });

        return RedirectToAction(nameof(Messages));
    }

    [Authorize(Roles = "Owner")]
    [HttpGet("messages")]
    public async Task<IActionResult> Messages(Guid? conversationId, CancellationToken cancellationToken)
    {
        var conversations = await db.Conversations
            .AsNoTracking()
            .OrderByDescending(x => x.LastMessageAtUtc)
            .Take(100)
            .Select(x => new ConversationSummaryViewModel(x.Id, x.VisitorName, x.LastMessageAtUtc))
            .ToListAsync(cancellationToken);

        var selectedId = conversationId ?? conversations.FirstOrDefault()?.Id;
        var selected = selectedId.HasValue
            ? await db.Conversations.AsNoTracking().SingleOrDefaultAsync(x => x.Id == selectedId, cancellationToken)
            : null;
        List<ChatMessageResponse> messages = selected is null
            ? new()
            : await db.Messages
                .AsNoTracking()
                .Where(x => x.ConversationId == selected.Id)
                .OrderBy(x => x.Id)
                .Take(500)
                .Select(x => new ChatMessageResponse(x.Sender, x.Body, x.CreatedAtUtc))
                .ToListAsync(cancellationToken);

        return View(new OwnerInboxViewModel
        {
            Conversations = conversations,
            SelectedConversationId = selected?.Id,
            SelectedVisitorName = selected?.VisitorName,
            Messages = messages
        });
    }

    [Authorize(Roles = "Owner")]
    [HttpPost("reply")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Reply(Guid conversationId, string body, CancellationToken cancellationToken)
    {
        var conversation = await db.Conversations
            .SingleOrDefaultAsync(x => x.Id == conversationId, cancellationToken);
        var messageBody = body?.Trim();

        if (conversation is not null && !string.IsNullOrWhiteSpace(messageBody) && messageBody.Length <= 2000)
        {
            var message = new ChatMessage
            {
                ConversationId = conversation.Id,
                Sender = "owner",
                Body = messageBody,
                CreatedAtUtc = DateTime.UtcNow
            };
            conversation.LastMessageAtUtc = message.CreatedAtUtc;
            db.Messages.Add(message);
            await db.SaveChangesAsync(cancellationToken);
        }

        return RedirectToAction(nameof(Messages), new { conversationId });
    }

    [Authorize(Roles = "Owner")]
    [HttpPost("logout")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return RedirectToAction(nameof(Login));
    }
}
