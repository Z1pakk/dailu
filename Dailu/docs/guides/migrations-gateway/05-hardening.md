# Phase 5 — Hardening

Goal: catch broken migrations before they reach production, limit what a compromised API can
do, and make every run traceable. Each section stands on its own, so do them in any order. The
order below goes from most to least value.

---

## 5.1 Write backward-compatible migrations (expand / contract)

This is a rule for writing migrations, not code. It matters most, because migrations run
**before** the new API is deployed. For a minute or two, the **old** API runs against the
**new** schema.

| Change | Safe in one release? | How |
|---|---|---|
| Add a table, or a nullable column | ✅ | Just do it |
| Add a NOT NULL column | ⚠️ | Give it a default value |
| Add an index | ✅ | Keep it small. A big table needs a raw `CREATE INDEX CONCURRENTLY` migration (it can't run inside a transaction) |
| Rename a column or table | ❌ | Release 1: add the new one and write both. Release 2: switch reads. Release 3: drop the old one |
| Drop a column or table | ❌ | Release 1: stop using it in code. Release 2: drop it |
| Change a column's type | ❌ | Treat it like a rename |

Add this table to the PR template or the ADR from phase 4, so it's checked during review.

## 5.2 Test migrations on every PR

Phase 1 already makes `--script` fail on missing migrations. Run it on every PR, and also apply
the result to an empty database, **twice**. Add a job to `.github/workflows/build.yml`:

```yaml
  migrations:
    name: Migrations apply cleanly
    runs-on: ubuntu-latest
    services:
      postgres:
        image: pgvector/pgvector:pg18
        env:
          POSTGRES_PASSWORD: test
        ports:
          - 5432:5432
        options: >-
          --health-cmd "pg_isready -U postgres"
          --health-interval 5s
          --health-retries 10
    steps:
      - uses: actions/checkout@v4
      - uses: actions/setup-dotnet@v5
        with:
          dotnet-version: ${{ env.DOTNET_VERSION }}   # same as the existing build job

      - name: Generate scripts (fails on model changes without a migration)
        run: dotnet run --project Dailu/src/Dailu.MigrationsRunner -c Release -- --script out

      - name: Apply twice (second run proves they're idempotent)
        env:
          PGPASSWORD: test
        run: |
          for i in 1 2; do
            jq -r '.scripts[].sql' out/migrations.json \
              | psql -h localhost -U postgres -v ON_ERROR_STOP=1 -q
          done
```

- Use the same Postgres image as `docker-compose.yml`, so extensions like `vector` and
  `pg_trgm` exist.
- Better still: apply the **previous** `main` scripts first, then the PR's. That tests the
  upgrade path, not only a fresh install. Download the last `migrations-<sha>` artifact from
  `main` for that.

## 5.3 Separate database users

Today, the API and the migrations use the same Postgres user, which owns everything. A SQL
injection or a hacked API could drop tables.

Target:

| User | Used by | Can |
|---|---|---|
| `dailu_migrator` | Gateway | Own the schemas and tables, run DDL |
| `dailu_app` | API | `SELECT`, `INSERT`, `UPDATE`, `DELETE` and use sequences. No DDL |

Run this once, as the current owner or a superuser:

```sql
CREATE ROLE dailu_migrator LOGIN PASSWORD '...';
CREATE ROLE dailu_app LOGIN PASSWORD '...';

-- hand existing objects to the migrator
REASSIGN OWNED BY <current_user> TO dailu_migrator;

-- for each module schema (habit, habit_entry, identity, ...):
GRANT USAGE ON SCHEMA <schema> TO dailu_app;
GRANT SELECT, INSERT, UPDATE, DELETE ON ALL TABLES IN SCHEMA <schema> TO dailu_app;
GRANT USAGE, SELECT ON ALL SEQUENCES IN SCHEMA <schema> TO dailu_app;

-- tables the migrator creates later get the same grants automatically
ALTER DEFAULT PRIVILEGES FOR ROLE dailu_migrator
    GRANT SELECT, INSERT, UPDATE, DELETE ON TABLES TO dailu_app;
ALTER DEFAULT PRIVILEGES FOR ROLE dailu_migrator
    GRANT USAGE, SELECT ON SEQUENCES TO dailu_app;
```

- **Gotcha: new schemas.** Default privileges cover new tables and sequences, but not new
  schemas. A new module's schema still needs `GRANT USAGE ON SCHEMA ... TO dailu_app`. Have the
  gateway run a fixed SQL block after the scripts: loop over `information_schema.schemata`
  (excluding `pg_*`, `information_schema` and `public`) and grant usage on each. The SQL is fixed
  in the gateway's code, not taken from the request.
- **Extensions** (`vector`, `pg_trgm`) need a privileged user. They already exist in production,
  so this only matters for a future extension. Create it by hand once, before that migration.
- **`__EFMigrationsHistory`** lives in each module schema. `dailu_app` gets `SELECT` on it through
  the grants above, which 5.5 needs.
- **Do it in this order:** create the roles, grant, put `dailu_migrator` in the gateway's
  Dokploy env and `dailu_app` in the API's, deploy, and check that the smoke test passes. Only
  then remove the old user's login.
- **Dev doesn't change:** locally the API still migrates with the one dev user.

## 5.4 Backups before migrating

The idempotent scripts can be re-run safely, but nothing can undo a `DROP COLUMN`.

- **Minimum:** turn on scheduled backups for the database in Dokploy (to S3 or similar), and test
  a restore once.
- **Better:** a backup right before each migration. Give the gateway a `pg_dump` step: install
  `postgresql-client` in its image, mount a volume at `/backups`, run
  `pg_dump -Fc -f /backups/<sha>.dump` per distinct connection string before the first script,
  and keep the last few files. If the dump fails, don't migrate.
- `pg_dump` needs read access to everything, which `dailu_migrator` has as the owner.

## 5.5 Readiness check for pending migrations

A safety net: if the API ever starts while a migration is missing, `/api/health/ready` should
say so, and the smoke test then fails instead of users hitting errors.

Next to `PostgresHealthCheck` in `src/Dailu.Infrastructure/Health/`, add a
`PendingMigrationsHealthCheck`:

- Get the `DbContext` types with `GetDbContextTypes()` from phase 1. Capture them at registration
  time and register them as a singleton list.
- For each one, `await db.Database.GetPendingMigrationsAsync()`. If any context has some, return
  `Unhealthy("HabitDbContext has 2 pending migrations")`.
- Register it with the same `ready` tag as the Postgres check.
- Cache the result for about a minute: the migrations can't change while the API runs, and the
  readiness endpoint may be polled often.

## 5.6 Run history

The CI artifact shows what was sent. A table shows what actually ran, even if CI logs expire.

- Give the gateway its own key, `ConnectionStrings__GatewayHistory`. That name doesn't match the
  `...PostgresConnectionString` regex, so a request can never send a script to it.
- Create the table once, by hand: `id`, `sha`, `run_id`, `actor`, `started_at`, `finished_at`,
  `status`, `scripts_sha256`, `results jsonb`.
- Insert a row when a run starts, and update it at the end, from the OIDC claims and the results
  list.

## 5.7 Manual approval (optional)

If you want a person to approve each production migration:

1. In GitHub, create an environment `production` with required reviewers.
2. Add `environment: production` to the `migrate` job.
3. In the gateway policy, also require `.RequireClaim("environment", "production")`.

Once a job uses an environment, its token's `sub` becomes `repo:Z1pakk/devhabit:environment:production`.
The `ref` and `job_workflow_ref` claims stay the same, so the checks from phase 2 keep working.

---

## Verify

- **5.2:** a PR that changes an entity without a migration fails the `migrations` job.
- **5.3:** with the API on `dailu_app`, the smoke test passes, and
  `psql -U dailu_app -c 'DROP TABLE habit.habits'` is refused.
- **5.4:** a restore of the latest backup into a scratch database works.
- **5.5:** point a local API at a database that is one migration behind: `/api/health/ready`
  returns 503 and names the context.
- **5.6:** after a deploy, the history table has a row with that commit's SHA and `applied`.
