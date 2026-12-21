# Phase 3 — Deploy the gateway

Goal: the gateway runs in Dokploy as an always-on Compose service. Its connection strings live
in the Dokploy env, and the only way to reach it is from `tag:ci` over Tailscale.

The old SSH path keeps working during this phase. Nothing calls the gateway yet.

---

## 3.1 Dockerfile

`src/Dailu.MigrationsGateway/Dockerfile`, the same shape as the runner's:

```dockerfile
# syntax=docker/dockerfile:1
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS base
USER $APP_UID
WORKDIR /app

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
ARG BUILD_CONFIGURATION=Release
WORKDIR /src
COPY Directory.Build.props Directory.Packages.props ./
COPY src/Dailu.MigrationsGateway/Dailu.MigrationsGateway.csproj src/Dailu.MigrationsGateway/
RUN dotnet restore "src/Dailu.MigrationsGateway/Dailu.MigrationsGateway.csproj"
COPY src/Dailu.MigrationsGateway/ src/Dailu.MigrationsGateway/
RUN dotnet publish "src/Dailu.MigrationsGateway/Dailu.MigrationsGateway.csproj" \
    -c $BUILD_CONFIGURATION -o /app/publish /p:UseAppHost=false

FROM base AS final
COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "Dailu.MigrationsGateway.dll"]
```

It copies only the gateway's own folder. That keeps the build small, and it proves the gateway
doesn't depend on module code.

## 3.2 Build workflow

The gateway rarely changes, so give it its own workflow instead of rebuilding it on every deploy:
`.github/workflows/build-migrations-gateway.yml`.

```yaml
name: Build Migrations Gateway

on:
  workflow_dispatch:
  push:
    branches: [main]
    paths:
      - Dailu/src/Dailu.MigrationsGateway/**
      - Dailu/Directory.Packages.props
      - .github/workflows/build-migrations-gateway.yml

jobs:
  build:
    runs-on: ubuntu-latest
    permissions:
      contents: read
      packages: write
    steps:
      - uses: actions/checkout@v4
      - uses: docker/login-action@v3
        with:
          registry: ghcr.io
          username: ${{ github.actor }}
          password: ${{ secrets.GITHUB_TOKEN }}
      - uses: docker/setup-buildx-action@v3
      - uses: docker/build-push-action@v6
        with:
          context: ./Dailu
          file: ./Dailu/src/Dailu.MigrationsGateway/Dockerfile
          push: true
          tags: |
            ghcr.io/z1pakk/dailo-migrations-gateway:latest
            ghcr.io/z1pakk/dailo-migrations-gateway:${{ github.sha }}
          cache-from: type=gha
          cache-to: type=gha,mode=max

  deploy:
    needs: build
    runs-on: ubuntu-latest
    steps:
      - uses: tailscale/github-action@v3
        with:
          oauth-client-id: ${{ secrets.TS_OAUTH_CLIENT_ID }}
          oauth-secret: ${{ secrets.TS_OAUTH_CLIENT_SECRET }}
          tags: tag:ci
      - run: curl --fail -X POST "${{ secrets.DOKPLOY_GATEWAY_WEBHOOK_URL }}"
```

The webhook is fine here. It's only a redeploy, and nothing has to wait for a result. Run the
workflow once by hand to get the first image.

## 3.3 Dokploy Compose service

Create a new **Compose** service, `dailu-migrations-gateway`:

```yaml
services:
  migrations-gateway:
    image: ghcr.io/z1pakk/dailo-migrations-gateway:latest
    pull_policy: always
    restart: unless-stopped
    env_file:
      - .env
    environment:
      ASPNETCORE_ENVIRONMENT: Production
      ASPNETCORE_HTTP_PORTS: 8080
    ports:
      - "<server-tailscale-ip>:8090:8080"
    read_only: true
    tmpfs:
      - /tmp
    cap_drop:
      - ALL
    security_opt:
      - no-new-privileges:true
    healthcheck:
      test:
        - CMD
        - bash
        - -c
        - >-
          exec 3<>/dev/tcp/127.0.0.1/8080 &&
          printf 'GET /health/live HTTP/1.1\r\nHost: localhost\r\nConnection: close\r\n\r\n' >&3 &&
          head -n 1 <&3 | grep -q ' 200 '
      interval: 30s
      timeout: 5s
      retries: 3
    networks:
      - dokploy-network

networks:
  dokploy-network:
    external: true
```

**Environment tab** (one line per module, values unquoted):

```
ConnectionStrings__HabitPostgresConnectionString=Host=...;Port=5432;Database=...;Username=...;Password=...
ConnectionStrings__HabitEntryPostgresConnectionString=Host=...
ConnectionStrings__HabitUserPostgresConnectionString=Host=...
ConnectionStrings__IdentityPostgresConnectionString=Host=...
ConnectionStrings__TagPostgresConnectionString=Host=...
ConnectionStrings__SearchPostgresConnectionString=Host=...
ConnectionStrings__AiCoachPostgresConnectionString=Host=...
```

Use the values that are in `/opt/ci-scripts/migrations.env` today, so the database user stays
the same. Phase 5 splits the users.

Notes:

- **No domain in Dokploy.** Traefik must never route to this service.
- **Bind to the Tailscale IP, not `8090:8080`.** Docker writes its own iptables rules and skips
  ufw, so a plain port mapping would be open on the public IP. Get the IP with
  `tailscale ip -4` on the server.
- **After a reboot,** if Docker starts before `tailscaled`, binding to that IP fails.
  `restart: unless-stopped` retries. Check it after your next reboot.
- **`read_only` and `cap_drop`:** the gateway writes nothing to disk and needs no Linux
  capabilities. ASP.NET needs a writable `/tmp`, which is what the `tmpfs` is for.
- **Image pull:** if the GHCR package is private, log the server in to GHCR once
  (`docker login ghcr.io` with a read-only token), or make the package public. It contains no
  secrets.
- **Check that the env reaches the container:** Dokploy writes the Environment tab to `.env` next
  to the compose file, and `env_file` loads it. Confirm it once with
  `docker exec <container> printenv | grep -c ConnectionStrings__`, which should print 7.
- In Dokploy, copy this service's **deploy webhook URL** into the GitHub secret
  `DOKPLOY_GATEWAY_WEBHOOK_URL`.

## 3.4 Tailscale ACL

Allow only CI runners to reach the port:

```json
"grants": [
  {
    "src": ["tag:ci"],
    "dst": ["tag:<your-server-tag>"],
    "ip": ["tcp:8090"]
  }
]
```

Add it next to the rules that already let `tag:ci` reach step-ca (8443) and SSH (22). Those two
go away in phase 4. If your policy still uses the older `acls` format, write the same rule as
`{"action": "accept", "src": ["tag:ci"], "dst": ["tag:<your-server-tag>:8090"]}`.

---

## Verify

1. The build workflow pushes `dailo-migrations-gateway:latest`, and the Dokploy deploy shows the
   container as healthy.
2. On the server, `docker exec <container> printenv | grep -c ConnectionStrings__` prints `7`.
3. On the server, `ss -ltnp | grep 8090` shows only the Tailscale IP, not `0.0.0.0`.
4. From a machine on the tailnet that **is not** `tag:ci`, `curl http://<tailscale-host>:8090/health/live`
   is blocked by the ACL. If you need to test it by hand, temporarily allow your own device,
   then remove that rule.
5. From an allowed device: `/health/live` returns 200, and `POST /migrate` with no token
   returns 401.
6. From the public internet, port 8090 doesn't answer.
