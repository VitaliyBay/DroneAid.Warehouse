# Deployment (Contabo + Coolify)

Decision: [ADR-0001](decisions/0001-hosting-contabo-coolify.md). Production is three containers, described by
[docker-compose.prod.yml](../docker-compose.prod.yml): `web` (Angular + Caddy, the only public service), `api`
(ASP.NET Core) and `db` (PostgreSQL). The same file runs locally.

## What the stack does

- `web` ([Dockerfile](../src/droneaid-barcelona-web/Dockerfile)): Node builds the Angular app, Caddy serves it and proxies
  `/api/*` to `api:8080` ([Caddyfile](../src/droneaid-barcelona-web/Caddyfile)). Coolify's Traefik terminates TLS and
  routes the domain to container port 80.
- `api` ([Dockerfile](../src/DroneAid.Barcelona.Api/Dockerfile)): runs as `Production`, listens on 8080 only on the
  internal network. Migrations and the seed run on startup. Healthchecks: `GET /health/live` (process is up, never touches the database; this is what the Docker healthcheck calls,
  so a database outage does not mark a healthy API unhealthy) and `GET /health/ready` (also needs PostgreSQL; point
  monitoring and alerts at it; `GET /health` is the same as ready). Logs are one JSON line per
  entry in `Production` (see [API errors, logging and health](architecture/api-errors-logging-health.md)).
- `db`: PostgreSQL 17 with the `postgres-data` volume and a `pg_isready` healthcheck. `api` waits for it.
- Start order: `db` healthy → `api` healthy → `web`.
- No service publishes a host port. Never publish `api` or `db` directly to the internet.
- A new backend project that the API image needs requires a matching `COPY …csproj` line in its Dockerfile.

## Before going public

- Every API call now needs a session ([ADR-0005](decisions/0005-authentication-sessions.md)), and there are roles now ([ADR-0006](decisions/0006-roles-and-permissions.md)), and donor links too, but administrator MFA is not built yet. Keep the site gated (Coolify basic auth on the resource, or
  Cloudflare Access) until they are. See [free deployment options](architecture/free-deployment-options.md).

## Variables

See [.env.prod.example](../.env.prod.example).

| Variable | Meaning |
|---|---|
| `POSTGRES_PASSWORD` | Required. Long random value. Set it before the first deploy: it is stored in the volume on first start. |
| `POSTGRES_USER`, `POSTGRES_DB` | Optional, default `droneaid`. |
| `ADMIN_USERNAME`, `ADMIN_PASSWORD` | Required. The first administrator (password at least 12 characters, long and random). Created on the first start when no account with that name exists; changing the password here later does **not** change the account. Mark the password as a secret in Coolify. |

Later secrets (identity provider, evidence storage) are added the same way, as environment variables, never in git.

## Local production-like run

```powershell
Copy-Item .env.prod.example .env.prod   # fill in real values
docker compose -f docker-compose.prod.yml --env-file .env.prod up --build
```

The stack has no published port by design; add an override file with `ports: ['4200:80']` on `web` to open it on
localhost. The everyday development stack is `compose.yaml` (see the README).

## Server setup (once)

1. Contabo: order a VPS with Ubuntu LTS, at least 4 GB RAM, an EU location. Add your SSH key. Allow ports 22, 80, 443 and
   8000 (Coolify UI; restrict to your IP where possible, close it once a domain is set) and close the rest.
2. Install Coolify with the one-line installer from <https://coolify.io/docs>.
3. DNS: `A` record for your domain (e.g. `warehouse.example.com`) → server IP.

## Deploy the app

1. Coolify → New Resource → **Docker Compose**, source: the GitHub repository (deploy key or GitHub App), branch `main`,
   compose file `/docker-compose.prod.yml`.
2. Environment variables: the table above.
3. Domain for the `web` service: `https://warehouse.example.com:80` (the port after the colon is the container port).
   Do not set a domain on `api` or `db`. Coolify's Traefik issues the TLS certificate.
4. Enable auto-deploy on push (webhook) if wanted. Deploy.
5. Check: `https://<domain>/api/drones/summary` without signing in answers `401`, then sign in. The health endpoints are
   **not** public (the web server answers `/health*` with 404); check them on the server:
   `docker exec <web-container> wget -qO- http://api:8080/health/ready` (expect `"status":"healthy"` and
   `"database":"healthy"`). An external uptime monitor will need a deliberate decision, see [#33](https://github.com/VitaliyBay/DroneAid.Warehouse/issues/33).

## Updates and maintenance

- App updates: push to `main` (or press Redeploy). Migrations apply on start (see [ADR-0004](decisions/0004-versioned-ef-migrations.md)). The first deploy that contains the versioned migrations has its own checklist: [Deploying the versioned-migrations change](#deploying-the-versioned-migrations-change-adr-0004).
- Rollback: redeploy a previous commit from Coolify's deployments list.
- OS updates are on you: `apt update && apt upgrade` regularly; enable `unattended-upgrades`. Update Coolify from its UI.

## Deploying the versioned-migrations change (ADR-0004)

For whoever deploys the first version that contains `LegacyDatabaseAdopter` (an agent or a person). A production
database created by an older version already holds all the tables and data. On start the API records the new baseline
migration in `__EFMigrationsHistory` **without creating, altering or deleting anything**. Follow the steps in order and
stop at any "STOP" line.

**Never, at any point:** `docker compose down -v`, deleting or recreating the `postgres-data` volume, Coolify's
"Delete persistent storage" / "Remove volumes", or changing `POSTGRES_PASSWORD` (it is stored in the volume on first
start; changing the variable later does not change the password and breaks the connection). Do not edit
`__EFMigrationsHistory` by hand unless a step below says so.

### 1. Before the deploy (read-only plus a backup)

Find the db container (`docker ps --filter name=db --format '{{.Names}}'`), then on the server:

```bash
DB=<db-container>
# Backup, then prove it is readable and copy it OFF the server.
docker exec $DB pg_dump -U droneaid -Fc droneaid > droneaid-pre-adr0004-$(date +%F).dump
ls -l droneaid-pre-adr0004-*.dump                       # must not be empty
docker exec -i $DB pg_restore --list < droneaid-pre-adr0004-*.dump | head   # must list tables
# Record the "before" state.
docker exec $DB psql -U droneaid -d droneaid -c '\dt'
docker exec $DB psql -U droneaid -d droneaid -c 'select * from "__EFMigrationsHistory"'
for t in users drones drone_components drone_issues drone_videos component_types component_stock component_requests drone_requests inventory_audit_events; do
  echo -n "$t: "; docker exec $DB psql -U droneaid -d droneaid -tAc "select count(*) from $t"; done
```

- **STOP** if the backup is empty or `pg_restore --list` fails. Do not deploy without a restorable backup.
- Expect these tables: `users, component_types, component_stock, component_requests, drone_requests, drones,
  drone_components, drone_issues, drone_videos, inventory_audit_events` (plus `__EFMigrationsHistory`). Expect the history
  to list `202611020001_AddDroneRequests`, `202611090001_AddDroneRegistry` and `202612160001_ReworkDroneStatuses`
  (the last one may be missing on an older database; the adopter then applies the status rename itself).
- **STOP and ask the owner** if a table is missing. The API will refuse to start on such a database (it names the
  missing tables); nothing is changed, so no restore is needed, but it must be fixed deliberately.
- Optional rehearsal (recommended for the first time): restore the dump into a throwaway local PostgreSQL 17 container
  and start the new API image against it; check the "after" state below. Never point a rehearsal at the production
  database.

### 2. Deploy

Redeploy from `main` in Coolify (or push). Keep the same environment variables. Watch the `api` logs. Do not start a
second copy of the API manually.

### 3. After the deploy (must all be true)

```bash
docker exec $DB psql -U droneaid -d droneaid -c 'select * from "__EFMigrationsHistory"'   # one row: ..._InitialCreate
# row counts: identical to the "before" numbers (the status rename changes values, not counts)
```

- `api` is healthy (`docker exec <web-container> wget -qO- http://api:8080/health/ready`; `/health*` is not public), and
  signing in works. Open a drone and check that its components, issues and videos are shown.
- The log line `Cannot load library libgssapi_krb5.so.2` is harmless noise.
- Restarting the `api` container once more changes nothing (history stays one row).

### 4. If something is wrong

- **API refuses to start with "missing tables"**: nothing was changed. Redeploy the previous commit (it runs against the
  same data) and report which tables are missing.
- **Any other failure after the baseline was recorded**: do not restore over the live database to "try again". Redeploy
  the previous commit first (the old migrations are idempotent, so the older version starts on the same data), keep the
  logs, and report. Restore the pre-deploy dump (`pg_restore --clean --if-exists`) only if data is actually wrong or
  missing, and only after confirming with the owner.
- Keep the dump until the new version has run for a few days.

## Backups (not automated yet)

Until automated off-host backups exist, take a manual dump and copy it off the server (`scp`):

```bash
docker exec <db-container> pg_dump -U droneaid -Fc droneaid > droneaid-$(date +%F).dump
```

Restore with `pg_restore -U droneaid -d droneaid --clean --if-exists`. Losing the server or its volume without a backup
loses all data. A backup that has never been restored does not count.

## Deploying the sign-in change (ADR-0005)

For whoever deploys the first version with real authentication (an agent or a person). Existing data is not touched:
a migration only **adds** two tables and three columns to `users` (all existing accounts stay active). Follow the steps
in order; stop at any "STOP" line.

1. **Before:** back up the database (`docker exec <db-container> pg_dump -U droneaid droneaid > backup.sql`).
2. **Set two secrets in Coolify first** on the stack: `ADMIN_USERNAME` (not `DAB_Test`) and `ADMIN_PASSWORD` (at least
   12 characters). Without them the API container does not start (compose refuses). Do not put them in git or in chat.
3. **Deploy.** On start the API applies the migration, creates the administrator, and **deactivates `DAB_Test`**.
4. **After (all must be true):**
   - `https://<domain>/api/drones` without signing in answers `401` with `{"code":"auth.required"...}`.
   - Signing in with the new administrator works and the registry shows the existing drones (the count is unchanged).
   - Signing in as `DAB_Test` with the old password fails.
   - API log (JSON lines) has the line "The configured administrator account was created" once and no errors.
5. **STOP** if the API restarts in a loop: read its log. "Admin:Password must be at least 12 characters" or "Admin:UserName
   cannot be the retired development account name" means the secrets need fixing (nothing else is wrong).
6. **Rollback:** redeploy the previous commit. The extra tables and columns are ignored by the old version, but it
   does not know about deactivation: `DAB_Test` with its known password works again. Keep the site gated while rolled back.
