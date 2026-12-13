# 0001. Hosting: Contabo VPS with Coolify

- Status: Proposed
- Date: 2026-12-13

## Context

Where does DroneAid Warehouse run in production? The app is three containers (Angular site on Caddy, ASP.NET Core API,
PostgreSQL) started with Docker Compose ([architecture](../architecture/README.md)). The earlier hosting notes
recommended an Oracle Always Free VM for a proof of concept and a small paid EU VPS for a dependable launch. The owner
already runs another project (Waypoint) on a Contabo VPS with Coolify and wants both projects deployed the same way.

Options considered:

- **Contabo VPS with Coolify**: Git-driven builds, Docker deploys, automatic TLS, one Compose resource per project, same
  operations as Waypoint. Cost: OS patching and backups stay with the owner.
- **Oracle Always Free VM**: free, but capacity may be unavailable and idle instances may be reclaimed.
- **Plain VPS with a hand-written compose and reverse proxy**: same operations burden as Coolify without the UI and
  automatic deploys.

## Decision

Host on the **Contabo VPS** running **Coolify**. Coolify builds the repository on push to `main` from
[docker-compose.prod.yml](../../docker-compose.prod.yml) and terminates TLS (Traefik) on the project's domain. Only the
`web` service is public; the `/api` route stays internal through Caddy. See [deployment.md](../deployment.md).

The application stays hosting-agnostic: it is configured only through environment variables and is plain OCI images plus
PostgreSQL. Nothing Coolify-specific enters the code base except documentation and the `SERVICE_FQDN_WEB_80` variable in
the production compose file.

## Consequences

- The owner is responsible for OS and Coolify updates and for backups. Backups are manual (`pg_dump`) until automated
  off-host backups exist ([roadmap](../roadmap.md)).
- Public exposure needs access control first (the API has none yet); see the warning in [deployment.md](../deployment.md).
- Single-instance deployment; fine for the MVP.
- The hosting recommendation in [architecture/README.md](../architecture/README.md) is superseded by this decision once it
  is accepted.
