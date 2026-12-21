using System.Text;
using AiCoach.Application.Persistence;
using AiCoach.Domain.Entities;
using AiCoach.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.AI;
using StrictId;

namespace AiCoach.Application.Coach;

public sealed class CoachHistoryBuilder(IAiCoachDbContext db, TimeProvider time)
{
    private const int MaxMessages = 20;
    private static readonly TimeSpan ResumeGap = TimeSpan.FromDays(1);

    public async Task<List<ChatMessage>> BuildAsync(
        Id<ConversationEntity> conversationId,
        CancellationToken ct
    )
    {
        var messages = db
            .ConversationMessages.AsNoTracking()
            .Where(m => m.ConversationId == conversationId);

        var summary = await messages
            .Where(m => m.Role == ConversationRole.Summary)
            .OrderByDescending(m => m.SummarizedUpToUtc) // the one covering the most wins
            .Select(m => new { m.Content, m.SummarizedUpToUtc })
            .FirstOrDefaultAsync(ct);
        var cutoff = summary?.SummarizedUpToUtc; // plain value → clean SQL parameter

        var recent = await messages
            .Where(m => m.Role != ConversationRole.Summary)
            .Where(m => cutoff == null || m.CreatedAtUtc > cutoff)
            .Where(m => m.Status == MessageStatus.Completed || m.Content != "")
            .OrderByDescending(m => m.CreatedAtUtc)
            .Take(MaxMessages) // only these rows are loaded
            .Select(m => new
            {
                m.Role,
                m.Content,
                m.CreatedAtUtc,
            })
            .ToListAsync(ct);
        recent.Reverse(); // oldest first for the model

        var now = time.GetUtcNow().UtcDateTime;
        var system = new StringBuilder(CoachPrompt.Render(now));
        if (summary is not null)
        {
            system.Append("\n\nEarlier in this conversation (summary):\n").Append(summary.Content);
        }
        // recent[^2]: the newest message is the user's just-saved one; the gap is to the one before it
        if (recent.Count >= 2 && now - recent[^2].CreatedAtUtc > ResumeGap)
        {
            system.Append(
                $"\n\nThe user is resuming this conversation after {(now - recent[^2].CreatedAtUtc).Days} days. "
                    + "Numbers in earlier messages may be outdated — call the tools again for anything current."
            );
        }

        var history = new List<ChatMessage> { new(ChatRole.System, system.ToString()) };
        history.AddRange(recent.Select(m => new ChatMessage(ToChatRole(m.Role), ToHistoryText(m.Role, m.Content, m.CreatedAtUtc))));
        return history;
    }

    // Only user messages carry their date: dated assistant messages teach the model to start
    // its own replies with "[yyyy-MM-dd]".
    private static string ToHistoryText(ConversationRole role, string content, DateTime createdAtUtc)
    {
        if (role == ConversationRole.User)
        {
            return $"[{createdAtUtc:yyyy-MM-dd}] {content}";
        }

        return content;
    }

    private static ChatRole ToChatRole(ConversationRole role)
    {
        if (role == ConversationRole.User)
        {
            return ChatRole.User;
        }

        return ChatRole.Assistant; // Summary rows never get here: they're filtered out above
    }
}
