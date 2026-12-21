# Phase 1: the user travels with the message

Goal: an integration event published during an HTTP request carries the user id in a RabbitMQ
header, and the consumer restores it. Then `ICurrentUserService.UserId` works inside an event
handler. So `HabitLookupService` and `HabitEntryLookupService`, which filter by the current
user, work there unchanged.

No weekly-insight code yet. This is infrastructure only.

```
HTTP request
  RabbitMqIntegrationEventBus (scoped)  ── reads ICurrentUserService.TryGetUserId()
    RabbitMqPublisher (singleton)       ── header x-user-id
                    ▼
RabbitMqQueueConsumer.OnReceivedAsync
  CreateAsyncScope()
  MessageUserContext.UserId = header    ── new, scoped
  CurrentUserService.UserId             ── claim first, then MessageUserContext
```

---

## Step 1.1: stop the `Guid.NewGuid()` fallback

`src/Dailu.Infrastructure/User/CurrentUserService.cs`. When there's no claim, `UserId` returns
`Guid.NewGuid()` today. Outside a request that means **a random user**: queries return nothing,
and nothing fails. Fix that first.

Add a safe read to `SharedKernel/User/ICurrentUserService.cs`:

```csharp
Guid? TryGetUserId();   // null when there is no user (background work)
```

In `CurrentUserService`:

- `TryGetUserId()` returns the claim as a `Guid`, or `null` when it's missing;
- `UserId` calls `TryGetUserId()` and **throws** `UnauthorizedAccessException` on `null`.

Callers that run outside a request too must switch to `TryGetUserId()`:

- `SharedInfrastructure/Persistence/Interceptors/AuditInterceptor.cs:38`. Integration workers
  (Strava, GitHub, Google Health, sync log cleanup) save through it. Use `Guid.Empty` for
  "system" when there's no user (check that `CreatedByUserId` is a non-null `Guid`).
- `Dailu.Infrastructure/CQRS/Pipelines/TracingBehavior.cs:31`. Only set the tag when there is a
  user.

Search for other `.UserId` reads of `ICurrentUserService` and check whether each one can run
outside a request.

**Note:** today those workers write a random GUID into `created_by_user_id`. After this step it
becomes `Guid.Empty`. That's more honest.

## Step 1.2: `MessageUserContext`

`src/Dailu.Infrastructure/User/MessageUserContext.cs`. A small scoped holder:

```csharp
public sealed class MessageUserContext
{
    public Guid? UserId { get; set; }
}
```

Register it as **scoped** in `Dailu.Infrastructure/User/Setup.cs`, next to
`CurrentUserService` (also scoped, so both see the same instance in one scope).

`CurrentUserService` gets it injected. `TryGetUserId()` returns the claim first; when there's
no claim, it returns `messageUserContext.UserId`.

## Step 1.3: the bus reads the user

`src/Dailu.Infrastructure/Messaging/RabbitMqIntegrationEventBus.cs` is scoped, so it can inject
`ICurrentUserService`. Pass the id to the publisher:

```csharp
await publisher.PublishAsync(integrationEvent, currentUser.TryGetUserId(), cancellationToken);
```

`RabbitMqPublisher` is a **singleton**. Don't inject `ICurrentUserService` into it: it would
capture one scope's user forever. That's why the bus passes the id in.

## Step 1.4: the publisher writes the header

`src/Dailu.Infrastructure/Messaging/RabbitMqPublisher.cs`. Add the `Guid? userId` parameter to
`PublishAsync`, and a constant next to `SequenceHeader`:

```csharp
public const string UserIdHeader = "x-user-id";
```

Where the `BasicProperties` are built, add the header only when there is a user:

```csharp
var headers = new Dictionary<string, object?> { [SequenceHeader] = (long)sequence };
if (userId is not null)
    headers[UserIdHeader] = userId.Value.ToString();
```

Put the constant where the consumer can see it too (both are in `Dailu.Infrastructure.Messaging`).

## Step 1.5: the consumer restores it

`src/Dailu.Infrastructure/Messaging/RabbitMqQueueConsumer.cs`, `OnReceivedAsync`, right after
`CreateAsyncScope()` and before `ModuleHandlers.InvokeAsync`:

```csharp
var userId = ReadUserId(delivery.BasicProperties);
if (userId is not null)
    scope.ServiceProvider.GetRequiredService<MessageUserContext>().UserId = userId;
```

`ReadUserId`: RabbitMQ returns string headers as **`byte[]`**, not `string`. So:

```csharp
if (properties.Headers?.TryGetValue(RabbitMqPublisher.UserIdHeader, out var raw) != true)
    return null;
if (raw is not byte[] bytes)
    return null;
if (!Guid.TryParse(Encoding.UTF8.GetString(bytes), out var id))
    return null;
return id;
```

`RabbitMqDeathHeader.cs` reads `x-death` in a similar way. Look at it for the style.

**Retries keep the header.** `RabbitMqQueueConsumer.cs:154` copies the original headers when it
republishes, and the dead-letter retry keeps them too. So a retried message still has its user.

## Step 1.6: the in-memory bus

`InMemoryIntegrationEventBus` (used when RabbitMQ is off) handles the event in the same request
scope, so the claim is already there. Nothing to do.

---

## Verify

1. Build. All tests green (`Test.SharedKernel` has a fake bus: update it if the interface
   changed).
2. Temporarily log `currentUser.UserId` in `AiCoachTurnCompletedIntegrationEventHandler`. Send a
   coach message. The log shows **your** user id, not a random one. Remove the log.
3. In the RabbitMQ management UI, get a message from the ai-coach queue (or look at a parked
   one). It has an `x-user-id` header.
4. Let a Strava/GitHub worker run. It still saves. `created_by_user_id` is
   `00000000-0000-0000-0000-000000000000`, and there's no exception.
