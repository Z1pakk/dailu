# Phase 1 — Runner script mode

Goal: `Dailu.MigrationsRunner --script <dir>` writes `<dir>/migrations.json` with one idempotent
SQL script per `DbContext`, without touching a database. Role seeding moves to the API so nothing
is lost when production stops running the runner's C# code.

The runner's current mode (migrate + seed) stays. It's still handy locally, and it's what
production uses until phase 4.

---

## 1.1 Share the DbContext list

`AddDatabaseInitialization` (`src/Dailu.Infrastructure/Database/DatabaseExtensions.cs`) finds
every `DbContext` from the service collection, in registration order. Script mode needs the
**same list in the same order**, so pull the query out into a public method and use it in both
places:

```csharp
public static IReadOnlyList<Type> GetDbContextTypes(this IServiceCollection services) =>
    services
        .Where(d =>
            !d.ServiceType.IsAbstract
            && !d.ServiceType.IsInterface
            && !d.ServiceType.IsGenericType
            && d.ServiceType != typeof(DbContext)
            && typeof(DbContext).IsAssignableFrom(d.ServiceType)
        )
        .Select(d => d.ServiceType)
        .Distinct()
        .ToList();
```

`AddDatabaseInitialization` then becomes `foreach (var type in builder.Services.GetDbContextTypes())`.

## 1.2 Contract: `migrations.json`

This file is the only thing the runner and the gateway share. Keep it small and stable:

```json
{
  "scripts": [
    {
      "context": "HabitDbContext",
      "connectionStringKey": "HabitPostgresConnectionString",
      "sql": "CREATE TABLE IF NOT EXISTS ... "
    }
  ]
}
```

In the runner:

```csharp
internal sealed record MigrationScript(string Context, string ConnectionStringKey, string Sql);

internal sealed record MigrationBundle(IReadOnlyList<MigrationScript> Scripts);
```

The gateway (phase 2) gets its own copy of these two records. Don't make a shared project for
them: the gateway must not reference any module code.

## 1.3 Which key belongs to which context

Every module follows the same naming: `HabitDbContext` → `HabitPostgresConnectionString`,
`AiCoachDbContext` → `AiCoachPostgresConnectionString`, and so on. Use that convention, and
check it against the real keys from each module's `Setup` constant so a rename fails loudly
instead of silently sending a script to the wrong key:

```csharp
string[] moduleKeys =
[
    Habit.Infrastructure.Setup.HabitDbConnectionString,
    HabitEntry.Infrastructure.Setup.HabitEntryDbConnectionString,
    HabitUser.Infrastructure.Setup.HabitUserDbConnectionString,
    Identity.Infrastructure.Setup.IdentityDbConnectionString,
    Tag.Infrastructure.Setup.TagDbConnectionString,
    AiCoach.Infrastructure.Setup.AiCoachDbConnectionString,
    Search.Infrastructure.Setup.SearchDbConnectionString,
];

static string KeyFor(Type contextType, string[] moduleKeys)
{
    var key = contextType.Name.Replace("DbContext", "", StringComparison.Ordinal)
        + "PostgresConnectionString";

    if (!moduleKeys.Contains(key))
        throw new InvalidOperationException(
            $"{contextType.Name} maps to '{key}', which is not a module connection string key."
        );

    return key;
}
```

Every module has a class called `Setup`, so write the full names as above.

## 1.4 Script mode in `Program.cs`

Order matters: the `Add...Persistence` calls read the connection strings right away
(`GetRequiredConnectionString` throws on empty), so the dummy values must be added **before**
them.

```csharp
var scriptDir = GetScriptDir(args); // null when not in script mode

var builder = Host.CreateApplicationBuilder(args);
builder.Services.AddDataProtection();

if (scriptDir is not null)
{
    // Generating a script never opens a connection. These only satisfy
    // GetRequiredConnectionString during registration.
    var dummies = new Dictionary<string, string?>();
    foreach (var key in moduleKeys)
        dummies[$"ConnectionStrings:{key}"] = "Host=unused";

    builder.Configuration.AddInMemoryCollection(dummies);
}

builder
    .Services.AddHabitPersistence(builder.Configuration)
    // ... the other modules, same order as today ...
    .AddSearchPersistence(builder.Configuration);

if (scriptDir is not null)
{
    var contextTypes = builder.Services.GetDbContextTypes();
    using var host = builder.Build();
    await WriteScriptsAsync(host, contextTypes, moduleKeys, scriptDir);
    return;
}

builder.AddDatabaseInitialization();
// ... the existing migrate mode, unchanged ...
```

`GetScriptDir`: return the argument after `--script`, or `null` when `--script` isn't there.
Fail with a clear message if `--script` is the last argument.

### Writing the scripts

```csharp
static async Task WriteScriptsAsync(
    IHost host,
    IReadOnlyList<Type> contextTypes,
    string[] moduleKeys,
    string scriptDir
)
{
    using var scope = host.Services.CreateScope();
    var scripts = new List<MigrationScript>();

    foreach (var contextType in contextTypes)
    {
        var db = (DbContext)scope.ServiceProvider.GetRequiredService(contextType);

        // Catches "changed the model, forgot Add-Migration" before anything is deployed.
        if (db.Database.HasPendingModelChanges())
            throw new InvalidOperationException(
                $"{contextType.Name} has model changes without a migration."
            );

        var sql = db.GetService<IMigrator>()
            .GenerateScript(options: MigrationsSqlGenerationOptions.Idempotent);

        scripts.Add(new MigrationScript(contextType.Name, KeyFor(contextType, moduleKeys), sql));
    }

    Directory.CreateDirectory(scriptDir);
    var path = Path.Combine(scriptDir, "migrations.json");
    await File.WriteAllTextAsync(path, JsonSerializer.Serialize(new MigrationBundle(scripts), JsonOptions));

    Console.WriteLine($"Wrote {scripts.Count} scripts to {path}");
}
```

- `GetService<IMigrator>()` is the `Microsoft.EntityFrameworkCore.Infrastructure` extension.
- `JsonOptions`: `new JsonSerializerOptions(JsonSerializerDefaults.Web)` for camelCase names,
  matching the contract in 1.2.
- **Idempotent** means each migration is wrapped in
  `IF NOT EXISTS (SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = ...)`. Running the
  whole script again is safe, and only missing migrations run. EF also wraps each migration in
  its own transaction.
- Keep the `MIGRATIONS_RUNNER_RESULT` lines for migrate mode only.

## 1.5 Seeding at API startup

Today, production roles are seeded only by the runner (`AddDatabaseInitialization` runs every
`IDataSeeder` after migrating). SQL scripts don't carry that, so the API has to do it.

In `DatabaseExtensions.cs`, add a seed-only variant next to the existing one:

```csharp
public static IHostApplicationBuilder AddDataSeeding(this IHostApplicationBuilder builder)
{
    builder.Services.AddHostedService<DataSeedingService>();
    return builder;
}
```

`DataSeedingService` is the seeder loop from `DatabaseInitializationService`, without the
migration loop. Move that loop into a shared private method so it isn't copied twice.

In `Dailu.Api/Program.cs`:

```csharp
if (!builder.IsOpenApiExecution())
{
    if (builder.Environment.IsDevelopment())
        builder.AddDatabaseInitialization(); // migrate + seed, as today
    else
        builder.AddDataSeeding(); // migrations already ran in CI
}
```

`RoleSeeder` checks `RoleExistsAsync` first, so running it on every start is fine. Because the
deploy only starts after `migrate` succeeds, the tables exist by then.

---

## Verify

1. Generate scripts locally (no database needed):

   ```bash
   dotnet run --project src/Dailu.MigrationsRunner -- --script ./out
   ```

   `out/migrations.json` has 7 entries, in the same order as the `Add...Persistence` calls, each
   with the right key.
2. Apply them to a throwaway Postgres, **twice**, to prove they're idempotent:

   ```bash
   docker run -d --name mig-test -e POSTGRES_PASSWORD=test -p 5499:5432 pgvector/pgvector:pg18
   for i in 1 2; do
     jq -r '.scripts[].sql' out/migrations.json \
       | PGPASSWORD=test psql -h localhost -p 5499 -U postgres -v ON_ERROR_STOP=1 -q
   done
   docker rm -f mig-test
   ```

   Both runs finish with no error.
3. Change an entity property without adding a migration and run step 1 again: it fails, naming
   the `DbContext`. Undo the change.
4. Start the API in Development as usual: migrations and roles still work. Run it once with
   `ASPNETCORE_ENVIRONMENT=Production` against a migrated database: roles get seeded, and no
   migration runs.
5. The runner's normal mode (no `--script`) still migrates as before.
