# Deployment (Contabo + Coolify)

Decision: [ADR-0001](decisions/0001-hosting-contabo-coolify.md). Production is three containers, described by
[docker-compose.prod.yml](../docker-compose.prod.yml): `web` (Angular + Caddy, the only public service), `api`
(ASP.NET Core) and `db` (PostgreSQL). The same file runs locally.

## What the stack does

- `web` ([Dockerfile](../src/droneaid-barcelona-web/Dockerfile)): Node builds the Angular app, Caddy serves it and proxies
  `/api/*` to `api:8080` ([Caddyfile](../src/droneaid-barcelona-web/Caddyfile)). Coolify's Traefik terminates TLS and
  routes the domain to container port 80.
- `api` ([Dockerfile](../src/DroneAid.Barcelona.Api/Dockerfile)): runs as `Production`, listens on 8080 only on the
  internal network. Migrations and the seed run on startup. Healthcheck: `GET /health`.
- `db`: PostgreSQL 17 with the `postgres-data` volume and a `pg_isready` healthcheck. `api` waits for it.
- Start order: `db` healthy → `api` healthy → `web`.
- No service publishes a host port. Never publish `api` or `db` directly to the internet.
- A new backend project that the API image needs requires a matching `COPY …csproj` line in its Dockerfile.

## Before going public

- **The API has no access control** and the seeded `DAB_Test` administrator has a known password (see
  `DatabaseInitializer.cs`). Gate the site (Coolify basic auth on the resource, or Cloudflare Access) until real
  authentication exists. See [free deployment options](architecture/free-deployment-options.md).

## Variables

See [.env.prod.example](../.env.prod.example).

| Variable | Meaning |
|---|---|
| `POSTGRES_PASSWORD` | Required. Long random value. Set it before the first deploy: it is stored in the volume on first start. |
| `POSTGRES_USER`, `POSTGRES_DB` | Optional, default `droneaid`. |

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
5. Check: `https://<domain>/api/…` health through the proxy, then sign in.

## Updates and maintenance

- App updates: push to `main` (or press Redeploy). Migrations apply on start (see [ADR-0004](decisions/0004-versioned-ef-migrations.md)). If the production database was created before versioned migrations, the first deploy of that change records the baseline in `__EFMigrationsHistory` without touching data (it refuses to start, with a clear message, if a table is missing); take a `pg_dump` backup before that deploy.
- Rollback: redeploy a previous commit from Coolify's deployments list.
- OS updates are on you: `apt update && apt upgrade` regularly; enable `unattended-upgrades`. Update Coolify from its UI.

## Backups (not automated yet)

Until automated off-host backups exist, take a manual dump and copy it off the server (`scp`):

```bash
docker exec <db-container> pg_dump -U droneaid -Fc droneaid > droneaid-$(date +%F).dump
```

Restore with `pg_restore -U droneaid -d droneaid --clean --if-exists`. Losing the server or its volume without a backup
loses all data. A backup that has never been restored does not count.
