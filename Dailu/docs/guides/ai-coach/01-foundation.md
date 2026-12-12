# Phase 1: foundation

Goal: the chat model runs locally, a new `ai-coach` module exists with its own AI client wiring,
and the API can reach it through `Microsoft.Extensions.AI`'s `IChatClient`. There are no
user-facing features yet.

This phase assumes **[the search module](../search/README.md) is already built** (at least
phase 1): Postgres and Ollama are already set up. `ai-coach` doesn't need pgvector itself —
conversations are plain relational data — but it configures its **own** AI client setup rather
than reusing `search`'s; see the decision below.

---

## Step 1.1: Packages (already in central package management)

`search` already added these to `Directory.Packages.props` — nothing new to add:

```xml
<PackageVersion Include="Microsoft.Extensions.AI" Version="10.10.0" />
<PackageVersion Include="Microsoft.Extensions.AI.Abstractions" Version="10.5.2" />
<PackageVersion Include="Microsoft.Extensions.AI.OpenAI" Version="10.10.1" />
<PackageVersion Include="OllamaSharp" Version="5.5.0" />
```

Reference them from the new projects the same way `search` does:
`AiCoach.Application` → `Microsoft.Extensions.AI.Abstractions` (for `IChatClient`, `AITool`,
`AIFunctionFactory`); `AiCoach.Infrastructure` → `Microsoft.Extensions.AI`,
`Microsoft.Extensions.AI.OpenAI`, `OllamaSharp`.

> **Version mismatch to fix first:** `Abstractions` is pinned at 10.5.2 while
> `Microsoft.Extensions.AI` 10.10.0 depends on `Abstractions` 10.10.0. A project that references
> only `Abstractions` (like `AiCoach.Application`) compiles against the old API, while the app
> runs with 10.10.0. Bump `Abstractions` to 10.10.0 so both match.

**Decision: `ai-coach` configures its own AI clients, duplicating `search`'s `AiOptions`/
`AiSetup.cs` instead of sharing a project.** They both end up binding the same `Ai:*` config
section with near-identical code. That's accepted duplication: it keeps each module's DI
composition fully self-contained, with no shared project the two have to version and deploy
together, and `Microsoft.Extensions.AI` clients are thin HTTP wrappers, so registering the same
provider twice costs nothing at runtime.

---

## Step 1.2: Pull the chat model

```bash
ollama pull qwen3:8b
```

Ollama itself is already installed and running from `search`'s foundation phase, listening on
`http://localhost:11434` — nothing new to install, just pull the model this module calls.

**Model choice:**
- `qwen3:8b` is a good free model for **tool calling**, which the coach depends on. Llama 3.1 8B
  is an alternative.
- Very small models (under about 4B) often ignore the tools or invent their arguments.

---

## Step 1.3: AI client wiring

`AiCoach.Infrastructure/Options/`, following the repo's `SharedKernel.Options.IOptions` pattern —
the same shape as `search`'s copy in `Search.Infrastructure/Options/`, because they read the
same config. Three files:

```csharp
// AiOptions.cs
public class AiOptions : IOptions
{
    public string SectionName => "Ai";

    [Required] public AiChatOptions Chat { get; init; } = new();
    [Required] public AiEmbeddingOptions Embeddings { get; init; } = new();
}

// AiChatOptions.cs
public class AiChatOptions
{
    public const string Ollama = "ollama";
    public const string OpenAiCompatible = "openai-compatible";

    [Required] public string Provider { get; init; } = Ollama;
    [Required] public string Endpoint { get; init; } = string.Empty;
    [Required] public string Model { get; init; } = string.Empty;
    public string? ApiKey { get; init; } = string.Empty;
}

// AiEmbeddingOptions.cs
public class AiEmbeddingOptions
{
    [Required] public string Provider { get; init; } = AiChatOptions.Ollama;
    [Required] public string Endpoint { get; init; } = string.Empty;
    [Required] public string Model { get; init; } = string.Empty;
    public string? ApiKey { get; init; } = string.Empty;
    [Range(1, 4096)] public int Dimensions { get; set; } = 768;
}
```

(`search` keeps the provider constants on `AiChatOptions` and reuses them for embeddings; do the
same here so the two copies stay easy to compare.)

> `ValidateDataAnnotations()` doesn't validate nested objects. Either add a small
> `IValidateOptions<AiOptions>` or check `Endpoint`/`Model` manually at startup. A missing
> model name should fail fast, not on the first message.

`AiCoach.Infrastructure/Ai/AiSetup.cs` (`search` keeps the same code as a private method in its
`Setup.cs`; a separate file is fine too). This is the only place in this module that knows which
provider is used — `Chat` is this module's main concern; `Embeddings` is registered too because
the guardrails hardening phase needs an `IEmbeddingGenerator`:

```csharp
using System.ClientModel;
using Microsoft.Extensions.AI;
using OllamaSharp;
using OpenAI;

internal static class AiSetup
{
    public static IServiceCollection AddAiClients(this IServiceCollection services)
    {
        services.AddValidateOptions<AiOptions>();

        services
            .AddChatClient(sp =>
            {
                var o = sp.GetRequiredService<AiOptions>().Chat;
                return o.Provider switch
                {
                    AiChatOptions.Ollama => new OllamaApiClient(new Uri(o.Endpoint), o.Model),
                    AiChatOptions.OpenAiCompatible =>
                        CreateOpenAi(o.Endpoint, o.ApiKey).GetChatClient(o.Model).AsIChatClient(),
                    _ => throw new InvalidOperationException($"Unknown AI provider '{o.Provider}'."),
                };
            })
            .UseFunctionInvocation(configure: f =>
            {
                f.MaximumIterationsPerRequest = 6;      // stops runaway tool loops (phase 2)
                f.IncludeDetailedErrors = false;        // never send exception details to the model
            })
            .UseOpenTelemetry()                // spans + token metrics in your existing OTel setup
            .UseLogging();

        services
            .AddEmbeddingGenerator(sp =>
            {
                var o = sp.GetRequiredService<AiOptions>().Embeddings;
                return o.Provider switch
                {
                    AiChatOptions.Ollama => (IEmbeddingGenerator<string, Embedding<float>>)
                        new OllamaApiClient(new Uri(o.Endpoint), o.Model),
                    AiChatOptions.OpenAiCompatible =>
                        CreateOpenAi(o.Endpoint, o.ApiKey).GetEmbeddingClient(o.Model).AsIEmbeddingGenerator(),
                    _ => throw new InvalidOperationException($"Unknown AI provider '{o.Provider}'."),
                };
            })
            .UseOpenTelemetry();

        return services;
    }

    // takes plain strings so chat and embedding options (two unrelated classes) can both use it
    private static OpenAIClient CreateOpenAi(string endpoint, string? apiKey) =>
        new(new ApiKeyCredential(apiKey ?? string.Empty),
            new OpenAIClientOptions { Endpoint = new Uri(endpoint) });
}
```

(Check the `FunctionInvokingChatClient` property names against your `Microsoft.Extensions.AI`
version — they've changed between releases.)

**Why `.UseX()` chains instead of one big constructor.** Each `Use...()` call wraps the client
returned so far in a decorator — a small object that implements the same `IChatClient` interface,
forwards the call to the one inside it, and adds one behavior on the way through. `UseLogging()`
logs, then calls the inner client; `UseOpenTelemetry()` starts a span, then calls *its* inner
client; `UseFunctionInvocation()` runs the entire tool-calling loop, calling the raw Ollama/OpenAI
client underneath for each turn. The result is a chain where **order changes behavior**, not just
which features are present — a decorator added *outside* `UseFunctionInvocation()` sees one call
per user turn (the whole tool loop looks like one logical request); a decorator added *inside* it
would see one call per tool invocation, several times per turn. That's exactly why a caching
layer belongs outside function invocation: added inside, it could return a stale or
wrong-user's tool result as if it were fresh.

Notes:
- `OllamaApiClient` implements both interfaces, so one class serves chat and embeddings.
- The pipeline order matters: `UseFunctionInvocation()` wraps the raw client. If you later add
  caching, put it **outside** function invocation so tool results are never cached across users.
- OpenTelemetry export needs nothing new: `src/Dailu.Infrastructure/Observability/Setup.cs`
  already has `.AddSource("Experimental.Microsoft.Extensions.AI")` (added for `search`).

### Configuration

Already done — `search` added the whole `Ai` section, `Chat` included. `appsettings.json` has it
with empty values (plus an `Ai:Search` block that only `search` reads), and
`appsettings.Development.json` has the local Ollama values:

```json
"Ai": {
  "Chat": {
    "Provider": "ollama",
    "Endpoint": "http://localhost:11434",
    "Model": "qwen3:8b",
    "ApiKey": ""
  },
  "Embeddings": {
    "Provider": "ollama",
    "Endpoint": "http://localhost:11434",
    "Model": "nomic-embed-text",
    "ApiKey": "",
    "Dimensions": 768
  }
}
```

Both modules bind their own `AiOptions` to this same `"Ai"` section independently — one JSON
section, two unrelated option classes reading from it. Unknown keys (`Ai:Search`) are ignored by
the binder.

---

## Step 1.4: Scaffold the `ai-coach` module

Copy the shape of an existing module (for example `tag`) into `src/modules/ai-coach/`:

```
src/modules/ai-coach/
  AiCoach.Domain/          entities: Conversation, ConversationMessage
  AiCoach.Application/     commands/queries, tools, prompts, IAiCoachDbContext, IntegratedServices/*
  AiCoach.Infrastructure/  DbContext, EF configs, migrations, AI client wiring, Setup
  AiCoach.Api/             endpoint group /ai-coach
  AiCoach.Integrations/    adapters over Habit.DataTransfer / HabitEntry.DataTransfer / Search.DataTransfer
```

Checklist (mirror what `Tag.*` does):

1. `AiCoach.Domain` already exists (an empty csproj, already in `Dailu.slnx` under
   `/src/modules/ai-coach/`). Give it the references `Tag.Domain` has (it needs
   `SharedKernel` for `BaseEntity` and `StrictId` for `Id<T>`), then create the other four
   projects and add them to the same `Dailu.slnx` folder. Copy the project references from the
   `Tag.*` csproj files, plus a reference to `Search.DataTransfer` from `AiCoach.Integrations`.
2. `AiCoach.Infrastructure/Database/Schema.cs` with `NAME = "ai_coach"`.
3. `AiCoachDbContext : AppDbContextBase, IAiCoachDbContext`, plus an
   `IDesignTimeDbContextFactory` copied from another module so `dotnet ef` works. No `UseVector()`
   needed here — that's only in `Search.Infrastructure`.
4. `Setup.cs` with `AddAiCoachPersistence` and `AddAiCoachModule` (which also calls
   `services.AddAiClients()` from step 1.3), following the pattern in
   `Search.Infrastructure/Setup.cs` (the newest module), with connection string name
   `AiCoachPostgresConnectionString`. Endpoints use the repo's `IEndpointGroup` pattern: an
   `AiCoachGroup : IEndpointGroup` in `AiCoach.Api` that does `app.MapGroup("/ai-coach")`, plus
   an `AiCoachApiRoot` assembly marker, registered with
   `services.AddEndpoints(assemblies: AiCoachApiRoot.Assembly)` — copy `SearchGroup` /
   `SearchApiRoot`.
5. Register it in `src/api/Dailu.Api/Program.cs`: `.AddAiCoachModule(builder.Configuration)`.
6. Add the empty `AiCoachPostgresConnectionString` to `Dailu.Api/appsettings.json` like the
   others, and the real value to `appsettings.Development.json`
   (`Host=localhost:5460;Database=dailo;Username=dailo;Password=Dailo123!@;...`, matching
   `HabitPostgresConnectionString` and the rest — same docker-compose Postgres, same database).
7. Update `src/tests/Dailu.ArchitectureTests/ModuleIsolationTests.cs`. It doesn't know about
   `search` yet either, so add **both** modules: an `["AiCoach"]` and a `["Search"]` entry in
   `InnerLayers` (Domain, Application, Api, Infrastructure) and in `AllAssemblies` (those plus
   DataTransfer/Integrations), and `[InlineData("AiCoach")]` / `[InlineData("Search")]` on the
   theory. Also add an `AiCoach.ArchitectureTests` project that copies
   `HabitUser.ArchitectureTests`. The isolation rules then check that `ai-coach` only reaches
   other modules through their `*.DataTransfer` projects.

   **Watch out: `Search.DataTransfer` leaks a `Search.Domain` type.** `ISearchDataTransferService`
   takes `IReadOnlySet<SearchEntityType>` and returns `SearchResultModel.EntityType`, and
   `SearchEntityType` lives in `Search.Domain` — an inner layer. If `AiCoach.Integrations` names
   that enum, the isolation test fails.

   **Decision: give `Search.DataTransfer` a notes-only method** that hides the enum:

   ```csharp
   // Search.DataTransfer/Models/NoteSearchResultModel.cs
   public sealed record NoteSearchResultModel(
       Id HabitEntryId, Id HabitId, string? HabitName, DateTime OccurredAtUtc,
       string Text, bool MatchedByText, bool MatchedByMeaning);

   // on ISearchDataTransferService
   Task<IReadOnlyList<NoteSearchResultModel>> SearchNotesAsync(
       string query, int take, DateTime? fromUtc = null, DateTime? toUtc = null,
       CancellationToken cancellationToken = default);
   ```

   Its implementation calls `search.SearchAsync(query, new HashSet<SearchEntityType> {
   SearchEntityType.HabitEntry }, take, fromUtc, toUtc, ct)` and maps the hits — the enum stays
   inside `search`. (The alternative, letting Domain enums cross through DataTransfer, is what
   `Habit.DataTransfer` already does with `HabitType`; it works only while `Habit.Domain`'s
   rules tolerate it, and it makes the "only DataTransfer" check weaker.)

Create the first migration (`AiCoach_Create`) from inside `AiCoach.Infrastructure`, following
AGENTS.md. It will be empty until phase 2 adds the conversation tables. That's fine.

---

## Step 1.5: A temporary "ping" endpoint

Add a throwaway, authorized endpoint to prove the chat client resolves. Delete it after phase 2.
Put it in `AiCoachGroup.MapGroupEndpoint`, where `group` is the `/ai-coach` route group:

```csharp
group.MapGet("/ping", async (IChatClient chat, CancellationToken ct) =>
{
    var reply = await chat.GetResponseAsync("Reply with exactly: pong", cancellationToken: ct);
    return TypedResults.Ok(new { reply = reply.Text });
}).RequireAuthorization();
```

---

## ✅ Verify

1. `ollama list` shows `qwen3:8b` alongside `nomic-embed-text` from the search module.
2. The migration applies cleanly (even though it's empty).
3. `GET /ai-coach/ping` returns something like `{ "reply": "pong" }`.
4. The architecture tests pass: `dotnet test src/tests/Dailu.ArchitectureTests`, now including
   the `AiCoach` and `Search` cases. No `ai-coach` type depends on a type from
   `Search.Domain`, `Search.Application` or `Search.Infrastructure` — only `Search.DataTransfer`.
   (The csproj chain still pulls those assemblies in transitively; the test checks type
   dependencies, not project references.)

Commit: `feat(ai-coach): module scaffold, chat client wiring`.
