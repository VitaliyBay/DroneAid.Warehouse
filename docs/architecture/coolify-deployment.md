# Deploying on a Contabo VPS with Coolify

DroneAid Warehouse runs as three containers (Caddy + Angular site, ASP.NET Core
API, PostgreSQL). [`compose.coolify.yaml`](../../compose.coolify.yaml) is the
production variant for Coolify's **Docker Compose** build pack. Unlike
`compose.yaml` it publishes no host ports, runs the API in `Production`, and has
healthchecks; Coolify's Traefik proxy provides the domain and HTTPS.

## Before going public

- **The API has no access control** and the seeded `DAB_Test` administrator has a
  known password (see `DatabaseInitializer.cs`). Put the site behind a gate (for
  example Coolify's basic-auth on the resource, or Cloudflare Access) until real
  authentication exists. See [free deployment options](free-deployment-options.md).

## One-time VPS setup

1. Install Coolify on the VPS (Ubuntu 22.04/24.04 recommended):
   `curl -fsSL https://cdn.coollabs.io/coolify/install.sh | sudo bash`
2. Open ports 22, 80, 443 and 8000 (Coolify UI, close it once a domain is set) in
   the Contabo firewall/panel.
3. Point a DNS `A` record (e.g. `warehouse.example.com`) at the VPS IP.

## Create the application

1. Coolify -> Project -> **New Resource** -> **Public/Private Repository** (connect
   GitHub with a deploy key or GitHub App for a private repo).
2. Branch `main`, build pack **Docker Compose**, **Docker Compose Location**
   `/compose.coolify.yaml`.
3. On the `web` service set the domain, e.g. `https://warehouse.example.com`.
   Coolify issues a Let's Encrypt certificate. Do not set a domain on `api` or `db`.
4. Environment variables: add `POSTGRES_PASSWORD` with a long random value (mark it
   as build-time not required). Set it before the first deploy: PostgreSQL stores it
   in the `postgres-data` volume on first start and later changes do not apply.
5. Enable **Automatic Deploy** (webhook) if you want deploys on push.
6. Deploy. The API creates and migrates the schema on startup.

## Operations

- Data lives in the `postgres-data` volume. Back it up regularly (for example
  `pg_dump` from the `db` container on a schedule, copied off the VPS).
- Rollback: redeploy a previous commit from Coolify's deployments list.
- The API listens on 8080 and the site proxies `/api/*` to it internally
  (`Caddyfile`), so only the `web` service is exposed.
