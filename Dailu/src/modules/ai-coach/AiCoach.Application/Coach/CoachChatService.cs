using System.Net.ServerSentEvents;
using System.Runtime.CompilerServices;
using System.Text;
using AiCoach.Application.Persistence;
using AiCoach.Domain.Aggregates;
using AiCoach.Domain.Entities;
using AiCoach.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;
using SharedKernel.Event;
using SharedKernel.User;
using StrictId;

namespace AiCoach.Application.Coach;

public class CoachChatService(
    ILogger<CoachChatService> logger,
    IAiCoachDbContext dbContext,
    IAiErrorClassifier errorClassifier,
    IEventDispatcher eventDispatcher,
    IChatClient chatClient,
    CoachHistoryBuilder historyBuilder,
    CoachTools tools,
    ICurrentUserService currentUserService,
    TimeProvider time
)
{
    public async IAsyncEnumerable<SseItem<CoachStreamEvent>> StreamReplyAsync(
        Id<ConversationEntity> conversationId,
        [EnumeratorCancellation] CancellationToken ct
    )
    {
        // Ownership check + saving the user message already happened in PrepareCoachTurnCommand.
        // This is the second check; the aggregate itself is restored only after the stream ends.
        await EnsureOwnedAsync(conversationId, ct);

        // one system message + newest 20 uncovered messages, date-prefixed (see "Building the history")
        var history = await historyBuilder.BuildAsync(conversationId, ct);
        var reply = new StringBuilder();
        var status = MessageStatus.Completed;

        MessageErrorCode? errorCode = null;
        string? errorDetail = null;

        var stream = chatClient.GetStreamingResponseAsync(history, BuildOptions(), ct);
        await using var e = stream.GetAsyncEnumerator(ct);

        while (true)
        {
            ChatResponseUpdate update;
            try
            {
                if (!await e.MoveNextAsync())
                {
                    break;
                }
                update = e.Current;
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                status = MessageStatus.Cancelled; // Stop / closed tab: keep what was streamed
                break;
            }
            catch (Exception ex) // includes an HTTP timeout (its OCE has ct not cancelled)
            {
                logger.LogError(
                    ex,
                    "Coach stream failed in conversation {ConversationId}",
                    conversationId
                );
                status = MessageStatus.Failed;
                errorCode = CoachErrors.Map(ex, errorClassifier);
                errorDetail = CoachErrors.Detail(ex);
                break;
            }

            foreach (var call in update.Contents.OfType<FunctionCallContent>())
            {
                yield return new(new CoachStreamEvent(Tool: call.Name), CoachStreamEventTypes.Tool);
            }

            if (!string.IsNullOrEmpty(update.Text))
            {
                reply.Append(update.Text);
                yield return new(
                    new CoachStreamEvent(Text: update.Text),
                    CoachStreamEventTypes.Delta
                );
            }

            // the provider's safety filter stopped the reply: no exception, just this finish reason
            if (update.FinishReason == ChatFinishReason.ContentFilter)
            {
                logger.LogWarning(
                    "Coach reply content-filtered in conversation {ConversationId}",
                    conversationId
                );
                status = MessageStatus.Failed;
                errorCode = MessageErrorCode.ContentFiltered;
                errorDetail = $"finish_reason=content_filter, model={update.ModelId}";
            }
        }

        var savedId = await SaveReplyAsync(
            conversationId,
            reply.ToString(),
            status,
            errorCode,
            errorDetail
        );

        if (status == MessageStatus.Cancelled)
        {
            yield break; // nobody is listening any more
        }

        // The reply couldn't be saved: still end the stream, or the client waits forever.
        if (savedId is null)
        {
            yield return new(
                new CoachStreamEvent(ErrorCode: MessageErrorCode.Unknown),
                CoachStreamEventTypes.Error
            );
            yield break;
        }

        if (status == MessageStatus.Failed)
        {
            yield return new(
                new CoachStreamEvent(MessageId: savedId.Value.ToId(), ErrorCode: errorCode),
                CoachStreamEventTypes.Error
            );
            yield break; // "error" ends the stream; no "done" after it
        }

        yield return new(
            new CoachStreamEvent(MessageId: savedId.Value.ToId()),
            CoachStreamEventTypes.Done
        );
    }

    /// <summary>
    /// Saves the reply and publishes the turn event. Returns null when saving failed (logged):
    /// a separate method because an iterator can't <c>yield</c> inside a try with a catch.
    /// </summary>
    private async Task<Id<ConversationMessageEntity>?> SaveReplyAsync(
        Id<ConversationEntity> conversationId,
        string reply,
        MessageStatus status,
        MessageErrorCode? errorCode,
        string? errorDetail
    )
    {
        try
        {
            // Restore late: the stream can run for many seconds, and a send from another tab in
            // the meantime changes the row's Version. Loading now keeps the concurrency window tiny.
            var aggregate = await RestoreAsync(conversationId);

            // the aggregate applies "(no answer)", cuts ErrorDetail and raises the summary event
            var savedId = aggregate.AddAssistantReply(
                reply,
                status,
                errorCode,
                errorDetail,
                time.GetUtcNow().UtcDateTime
            );

            // PrepareCoachTurnCommand ran on this same scoped DbContext and left its copy of the
            // conversation tracked; attaching a second instance with the same key would throw.
            DetachConversation(conversationId);

            dbContext.Conversations.Update(aggregate.ToEntity()); // tracked → its event is collected
            dbContext.ConversationMessages.AddRange(aggregate.ConsumeNewMessages());

            await dbContext.SaveChangesAsync(CancellationToken.None); // save even if the client left

            var events = dbContext.ConsumeEvents();
            if (events.Count > 0)
            {
                await eventDispatcher.SendAsync(events, CancellationToken.None);
            }

            return savedId;
        }
        catch (Exception ex)
        {
            logger.LogError(
                ex,
                "Saving the coach reply failed in conversation {ConversationId}",
                conversationId
            );
            return null;
        }
    }

    private void DetachConversation(Id<ConversationEntity> conversationId)
    {
        var tracked = dbContext.Conversations.Local.FirstOrDefault(c => c.Id == conversationId);
        if (tracked is not null)
        {
            dbContext.Conversations.Entry(tracked).State = EntityState.Detached;
        }
    }

    private ChatOptions BuildOptions() =>
        new()
        {
            Tools = tools.All(),
            MaxOutputTokens = 1024,
            Temperature = 0.3f,
        };

    private async Task EnsureOwnedAsync(Id<ConversationEntity> conversationId, CancellationToken ct)
    {
        var owned = await dbContext.Conversations.AnyAsync(
            c => c.Id == conversationId && c.UserId == currentUserService.UserId,
            ct
        );

        // PrepareCoachTurnCommand already returned 404 for this; getting here means a bug
        if (!owned)
        {
            throw new InvalidOperationException(
                $"Conversation {conversationId} not found or not owned."
            );
        }
    }

    private async Task<ConversationAggregate> RestoreAsync(Id<ConversationEntity> conversationId)
    {
        // no ct: the reply is saved even if the client disconnected
        var entity = await dbContext
            .Conversations.AsNoTracking()
            .FirstAsync(c => c.Id == conversationId, CancellationToken.None);

        return ConversationAggregate.Restore(entity);
    }
}
