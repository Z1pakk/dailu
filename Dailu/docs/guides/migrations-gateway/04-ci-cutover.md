# Phase 4 — CI cutover and cleanup

Goal: `deploy.yml`'s `migrate` job uses the gateway, and everything the SSH path needed is gone.

---

## 4.1 New secret

| Secret | Value |
|---|---|
| `MIGRATIONS_GATEWAY_URL` | `http://<server-tailscale-host-or-ip>:8090` |

That's the only new one. There's no token: OIDC replaces it.

## 4.2 The new `migrate` job

Replace the whole `migrate` job in `.github/workflows/deploy.yml`:

```yaml
  migrate:
    name: Run DB Migrations
    runs-on: ubuntu-latest
    needs: build-and-push
    timeout-minutes: 20
    permissions:
      contents: read
      packages: read
      id-token: write   # lets this job ask GitHub for an OIDC token

    steps:
      - name: Log in to GitHub Container Registry
        uses: docker/login-action@v3
        with:
          registry: ghcr.io
          username: ${{ github.actor }}
          password: ${{ secrets.GITHUB_TOKEN }}

      - name: Generate migration scripts
        run: |
          IMAGE="${MIGRATIONS_IMAGE,,}:${{ github.sha }}"
          mkdir -p out
          docker run --rm --user "$(id -u):$(id -g)" -v "$PWD/out:/out" "$IMAGE" --script /out
          jq -r '.scripts[] | "\(.context) -> \(.connectionStringKey)"' out/migrations.json

      - name: Keep the scripts
        uses: actions/upload-artifact@v4
        with:
          name: migrations-${{ github.sha }}
          path: out/migrations.json
          retention-days: 90

      - name: Connect to Tailscale
        uses: tailscale/github-action@v3
        with:
          oauth-client-id: ${{ secrets.TS_OAUTH_CLIENT_ID }}
          oauth-secret: ${{ secrets.TS_OAUTH_CLIENT_SECRET }}
          tags: tag:ci

      # The gateway trusts this token only if it was issued to deploy.yml on main of this repo.
      # It lives a few minutes and is never stored.
      - name: Apply migrations via gateway
        run: |
          set -euo pipefail
          OIDC=$(curl -fsS -H "Authorization: Bearer $ACTIONS_ID_TOKEN_REQUEST_TOKEN" \
            "$ACTIONS_ID_TOKEN_REQUEST_URL&audience=dailu-migrations" | jq -r .value)
          echo "::add-mask::$OIDC"

          curl --fail-with-body --max-time 900 -sS -X POST \
            -H "Authorization: Bearer $OIDC" \
            -H "Content-Type: application/json" \
            --data-binary @out/migrations.json \
            "${{ secrets.MIGRATIONS_GATEWAY_URL }}/migrate" | jq .
```

And at the top of the workflow, so two quick pushes don't migrate at the same time:

```yaml
concurrency:
  group: deploy-production
  cancel-in-progress: false
```

Notes:

- **`MIGRATIONS_IMAGE`** is the workflow-level env value. Only `build-and-push` lowercases it, so
  `${MIGRATIONS_IMAGE,,}` does it again here.
- **`--user`** lets the container write into the mounted `out` folder. The image runs as
  `$APP_UID`, which isn't the runner's user.
- **Generate first, Tailscale second:** script generation needs no network to the server, so a
  broken model check fails before CI joins the tailnet.
- **`--fail-with-body`** fails the job on a 400, 409 or 500 and still prints the gateway's
  per-script results.
- **The artifact** is your record of exactly which SQL ran on each deploy.
- `deploy` keeps `needs: [build-and-push, migrate]`, so the gate stays as it is.

### First run: check the claims

If the first call returns 403 and not 401, the token is valid but a claim doesn't match. Add this
step once, before "Apply migrations", to see the real values:

```yaml
      - name: Show OIDC claims (temporary)
        run: |
          OIDC=$(curl -fsS -H "Authorization: Bearer $ACTIONS_ID_TOKEN_REQUEST_TOKEN" \
            "$ACTIONS_ID_TOKEN_REQUEST_URL&audience=dailu-migrations" | jq -r .value)
          PAYLOAD=$(echo "$OIDC" | cut -d. -f2 | tr '_-' '/+')
          while [ $(( ${#PAYLOAD} % 4 )) -ne 0 ]; do PAYLOAD="$PAYLOAD="; done
          echo "$PAYLOAD" | base64 -d | jq '{repository, ref, event_name, job_workflow_ref}'
```

It only prints the claims, never the signature, so the token can't be reused from the log. Fix
`appsettings.json` from what it prints (case matters), then remove the step.

## 4.3 Cutover order

1. Merge a change with **no new migration**. All 7 scripts are no-ops, so this tests the whole
   path safely. `migrate` passes, then `deploy` and `smoke-test` pass.
2. Merge a small, harmless migration (for example a new index) and watch it apply.
3. Only then remove the old path (4.4).

If step 1 fails and you need to deploy, revert the `deploy.yml` change. The SSH path is still
there until 4.4.

## 4.4 Remove the SSH path

**GitHub:**
- Remove the "Install step CLI", "Bootstrap trust in step-ca", "Get a short-lived SSH
  certificate" and "Run migrations over certificate-authenticated SSH" steps (already gone if
  you replaced the whole job).
- Delete the secrets `DOKPLOY_CA_URL`, `DOKPLOY_CA_FINGERPRINT`,
  `DOKPLOY_CA_PROVISIONER_PASSWORD` and `DOKPLOY_SSH_HOST`.

**Server:**
- Remove the `Match User ci-migrate` block from `/etc/ssh/sshd_config`. Run `sudo sshd -t`
  before `sudo systemctl restart sshd`.
- `sudo userdel ci-migrate`
- `sudo rm -rf /opt/ci-scripts` (`migrations.env` holds a connection string, so make sure it's
  gone).
- Remove the `ci-migrate` sudoers entry, if you added one for `run-migrations-as-root.sh`.
- If nothing else uses step-ca: stop and disable it, and remove `/etc/ssh/step_ssh_user_ca.pub`
  and the `TrustedUserCAKeys` line.

**Tailscale:**
- Remove the `tag:ci` rules for ports 8443 and 22. Keep 8090.

**Code and docs:**
- `Dailu.MigrationsRunner/Program.cs`: the comment above the try/catch talks about CI checking
  logs for the `MIGRATIONS_RUNNER_RESULT` lines. CI no longer runs migrate mode, so rewrite it as
  "local use".
- `docs/guides/ci-migrations-setup_done.md`: add a note at the top saying it's replaced by this
  guide, and link here. Keep the file as history; `Dailu.slnx` lists it.
- `docs/adr/008_production_migrations.md`: add an ADR (`010_migrations_gateway.md`) that
  supersedes the SSH part, and mark 008 as superseded in its Status section.
- Add this guide's README to `Dailu.slnx` next to the old guide, if you want it in the solution.

---

## Verify

1. A push to `main` with no migrations: `migrate` shows 7 `applied` results, and
   `deploy` and `smoke-test` pass.
2. The `migrations-<sha>` artifact is attached to the run.
3. `ssh ci-migrate@<server>` no longer works, and `/opt/ci-scripts` is gone.
4. Remove one `ConnectionStrings__...` line from the gateway's Dokploy env, redeploy the gateway,
   and re-run the last `Deploy` workflow: `migrate` fails with the "not configured on the
   gateway" message, and `deploy` doesn't run. Put the line back.

Don't test the `ref` check by running `deploy.yml` from another branch: `build-and-push` would
push that branch's images as `:latest`. The gateway's policy is covered by phase 2's 401 check
and the claims you printed in 4.2.
