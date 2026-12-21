# Phase 2 — The gateway service

Goal: a small minimal API, `Dailu.MigrationsGateway`, with one endpoint, `POST /migrate`. It
accepts `migrations.json` from phase 1, checks that the caller is `deploy.yml` on `main`, and
runs each script against the module's own connection string.

It references **no** module or `Dailu.Infrastructure` project. It doesn't know about EF, only
about SQL text and connection-string keys. That's why it never needs to change when a module is
added.

---

## 2.1 Project

- `src/Dailu.MigrationsGateway/Dailu.MigrationsGateway.csproj`, using `Microsoft.NET.Sdk.Web`.
- Packages:
  - `Npgsql`: not in `Directory.Packages.props` yet. Add a `PackageVersion` that matches the
    Npgsql version already used by `Npgsql.EntityFrameworkCore.PostgreSQL`.
  - `Microsoft.AspNetCore.Authentication.JwtBearer`: already there.
- Add it to `Dailu.slnx` under `/src/`.

## 2.2 Contract

A copy of the phase 1 records, plus what the endpoint returns:

```csharp
public sealed record MigrationScript(string Context, string ConnectionStringKey, string Sql);

public sealed record MigrationBundle(IReadOnlyList<MigrationScript> Scripts);

public sealed record ScriptResult(string Context, string Status, long DurationMs, string? Error);
```

## 2.3 GitHub OIDC authentication

Every GitHub Actions job with `permissions: id-token: write` can ask GitHub for a signed JWT that
describes the run: repository, branch, workflow file, commit, and who triggered it. The gateway
checks GitHub's signature and those claims. No secret is stored anywhere.

`appsettings.json` (none of this is secret):

```json
{
  "Gateway": {
    "Audience": "dailu-migrations",
    "Repository": "Z1pakk/devhabit",
    "Ref": "refs/heads/main",
    "WorkflowRefPrefix": "Z1pakk/devhabit/.github/workflows/deploy.yml@"
  }
}
```

```csharp
var gateway = builder.Configuration.GetSection("Gateway");

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.Authority = "https://token.actions.githubusercontent.com";
        options.Audience = gateway["Audience"];
        options.MapInboundClaims = false; // keep GitHub's claim names as they are
    });

builder.Services.AddAuthorization(options =>
{
    options.AddPolicy("DeployFromMain", policy => policy
        .RequireClaim("repository", gateway["Repository"]!)
        .RequireClaim("ref", gateway["Ref"]!)
        .RequireClaim("event_name", "push", "workflow_dispatch")
        .RequireAssertion(ctx => ctx.User.HasClaim(c =>
            c.Type == "job_workflow_ref"
            && c.Value.StartsWith(gateway["WorkflowRefPrefix"]!, StringComparison.Ordinal))));
});
```

- `Authority` makes the handler download GitHub's signing keys from
  `https://token.actions.githubusercontent.com/.well-known/openid-configuration`, so the gateway
  needs outbound internet.
- **`audience`** is a value CI picks when it asks for the token (phase 4). Using your own value
  means a token minted for some other service can't be replayed here.
- **`job_workflow_ref`** names the workflow file the job is defined in. Without this check, any
  other workflow on `main` (`claude-review.yml`, `renovate.yml`, ...) could get in.
- **Claim values are case-sensitive.** In phase 4's first run, print the token's claims (see
  there) and copy `repository` exactly.
- **Never log the raw token.** Log claims like `sha`, `actor` and `run_id` instead.

## 2.4 The endpoint

```csharp
const long AdvisoryLockId = 0x4D49475241544531; // any fixed number, the same on every run
var keyRegex = new Regex("^[A-Za-z]+PostgresConnectionString$", RegexOptions.Compiled);
var runLock = new SemaphoreSlim(1, 1);

var migrate = app.MapPost("/migrate", async (
    MigrationBundle bundle,
    ClaimsPrincipal user,
    IConfiguration config,
    ILogger<Program> logger) =>
{
    var problem = Validate(bundle, config, keyRegex);
    if (problem is not null)
        return Results.BadRequest(problem);

    if (!await runLock.WaitAsync(0))
        return Results.Conflict("A migration is already running.");

    try
    {
        logger.LogInformation(
            "Migrating {Count} scripts for sha {Sha}, run {RunId}, actor {Actor}",
            bundle.Scripts.Count, user.FindFirstValue("sha"),
            user.FindFirstValue("run_id"), user.FindFirstValue("actor"));

        var results = new List<ScriptResult>();
        foreach (var script in bundle.Scripts)
        {
            var result = await RunScriptAsync(script, config, logger);
            results.Add(result);

            if (result.Status != "applied")
                return Results.Json(results, statusCode: StatusCodes.Status500InternalServerError);
        }

        return Results.Ok(results);
    }
    finally
    {
        runLock.Release();
    }
});

if (!app.Environment.IsDevelopment())
    migrate.RequireAuthorization("DeployFromMain");
```

- **Auth is off only in Development**, so you can test locally with plain `curl`. The container
  image defaults to Production, so you can't forget to turn it on.
- **Validate everything before running anything.** A missing key then fails before any SQL runs,
  not halfway through.
- **Stop at the first failure.** Later scripts may depend on earlier ones. The response shows
  which scripts were applied and which one failed.
- **No `CancellationToken` from the request.** If CI's connection drops, don't kill a migration
  halfway. Let it finish, then answer.

### Validation

```csharp
static string? Validate(MigrationBundle bundle, IConfiguration config, Regex keyRegex)
{
    if (bundle.Scripts is null || bundle.Scripts.Count == 0)
        return "No scripts.";

    foreach (var script in bundle.Scripts)
    {
        if (!keyRegex.IsMatch(script.ConnectionStringKey))
            return $"Invalid key '{script.ConnectionStringKey}'.";

        if (string.IsNullOrWhiteSpace(config.GetConnectionString(script.ConnectionStringKey)))
            return $"'{script.ConnectionStringKey}' is not configured on the gateway "
                + $"(env var ConnectionStrings__{script.ConnectionStringKey}).";

        if (string.IsNullOrWhiteSpace(script.Sql))
            return $"Empty script for {script.Context}.";
    }

    return null;
}
```

The "not configured" message is the one you'll see when a new module's env line is missing in
Dokploy. It's the same kind of message as the original error.

### Running one script

```csharp
static async Task<ScriptResult> RunScriptAsync(
    MigrationScript script,
    IConfiguration config,
    ILogger logger)
{
    var started = Stopwatch.GetTimestamp();

    // No pooling: session settings and the advisory lock must die with this connection.
    var connectionString = new NpgsqlConnectionStringBuilder(
        config.GetConnectionString(script.ConnectionStringKey)) { Pooling = false }.ConnectionString;

    await using var connection = new NpgsqlConnection(connectionString);
    await connection.OpenAsync();

    // A second run (another gateway, a manual run) must wait its turn, not interleave.
    await using (var lockCommand = new NpgsqlCommand("SELECT pg_try_advisory_lock(@id)", connection))
    {
        lockCommand.Parameters.AddWithValue("id", AdvisoryLockId);
        if (!(bool)(await lockCommand.ExecuteScalarAsync())!)
            return new ScriptResult(script.Context, "locked", 0, "Another migration holds the lock.");
    }

    try
    {
        // Fail fast instead of queueing behind a busy table and blocking every API query.
        await using (var timeout = new NpgsqlCommand("SET lock_timeout = '5s'", connection))
            await timeout.ExecuteNonQueryAsync();

        await using var command = new NpgsqlCommand(script.Sql, connection) { CommandTimeout = 600 };
        await command.ExecuteNonQueryAsync();

        var ms = (long)Stopwatch.GetElapsedTime(started).TotalMilliseconds;
        logger.LogInformation("{Context}: applied in {Ms} ms", script.Context, ms);
        return new ScriptResult(script.Context, "applied", ms, null);
    }
    catch (PostgresException ex)
    {
        var ms = (long)Stopwatch.GetElapsedTime(started).TotalMilliseconds;
        logger.LogError(ex, "{Context}: failed", script.Context);
        return new ScriptResult(script.Context, "failed", ms, $"{ex.SqlState}: {ex.MessageText} {ex.Where}");
    }
}
```

- **Advisory lock:** `SemaphoreSlim` only protects one gateway process. The Postgres lock also
  covers a restarted gateway and a manual run. It's released when the connection closes, which
  is why pooling is off.
- **`lock_timeout`:** an `ALTER TABLE` needs an exclusive lock. Without a timeout, it waits behind
  a long query, and every API query then waits behind the `ALTER`. Five seconds and a failed run
  is better: just run CI again.
- **One `NpgsqlCommand` with the whole script works:** Npgsql sends multi-statement text as is,
  including EF's `DO $EF$ ... $EF$` blocks.
- **`CommandTimeout = 600`:** a slow index build shouldn't hit Npgsql's 30-second default.
- **A partial run is fine:** each migration commits on its own, and the scripts are idempotent.
  Fix the problem and run again; already-applied migrations are skipped.

## 2.5 Smaller things

- `builder.WebHost.ConfigureKestrel(o => o.Limits.MaxRequestBodySize = 10 * 1024 * 1024);`
- `app.MapGet("/health/live", () => Results.Ok())` for the container healthcheck (anonymous).
- Log only key names, never connection strings or the token.
- `app.UseAuthentication(); app.UseAuthorization();` before mapping the endpoints.

---

## Verify

Run Postgres (`docker compose up` as usual) and the gateway in Development, with the dev
connection strings in its `appsettings.Development.json`, then:

1. `curl -X POST localhost:<port>/migrate -H "Content-Type: application/json" --data-binary @out/migrations.json`
   returns 200 and 7 `applied` results.
2. The same call again: still 200. The scripts are idempotent.
3. Remove one key from the gateway's config and call it again: 400, naming the missing env var,
   and no script runs.
4. Break one script by hand (put bad SQL in the JSON): 500, the earlier scripts are `applied`,
   that one is `failed` with the Postgres message, and later ones don't run.
5. Run with `ASPNETCORE_ENVIRONMENT=Production` and call without a token: 401.
