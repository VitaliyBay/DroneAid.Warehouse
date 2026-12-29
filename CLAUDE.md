# DroneAid Warehouse — guide for AI assistants

Responsive web app that tracks community drone builds (DroneAid Barcelona) from components through quality control,
flight test and delivery. Current scope: the drone registry MVP. UI is translated (English, Ukrainian, Spanish,
Catalan); code, docs and commits are in **English**.

## Read before working

| You are about to… | Read |
|---|---|
| Build any feature | The GitHub issue (`gh issue view N`), the matching spec in [docs/features/](docs/features/), [docs/roadmap.md](docs/roadmap.md) (which stage) |
| Start from an unclear idea | `/product-discovery`, [docs/PROJECT_INTENT.md](docs/PROJECT_INTENT.md), [docs/open-questions.md](docs/open-questions.md) |
| Touch structure, hosting, Docker | [docs/architecture/README.md](docs/architecture/README.md), [docs/decisions/](docs/decisions/) |
| Deploy or change production config | [docs/deployment.md](docs/deployment.md), [ADR-0001](docs/decisions/0001-hosting-contabo-coolify.md) |
| Write code or tests | [docs/conventions.md](docs/conventions.md), [docs/testing.md](docs/testing.md) |
| Build UI | [docs/architecture/design-system.md](docs/architecture/design-system.md), [docs/features/localization.md](docs/features/localization.md) |
| Touch auth, roles, permissions | [docs/features/identification-and-access.md](docs/features/identification-and-access.md) |

## Stack

.NET 10 · ASP.NET Core API (MVC controllers) · EF Core + PostgreSQL · Angular 22 (static files served by Caddy, `/api`
proxied to the API) · xUnit (unit + `WebApplicationFactory` integration tests) · Playwright e2e · Docker Compose.
Hosting: Contabo VPS + Coolify.

## Layout

```
src/DroneAid.Barcelona.Api/       ASP.NET Core API (Controllers, Contracts, Data, Models, Migrations, Security, Inventory)
src/droneaid-barcelona-web/       Angular app + Caddyfile + Dockerfile
tests/DroneAid.Barcelona.Api.Tests/             unit tests
tests/DroneAid.Barcelona.Api.IntegrationTests/  HTTP contract tests (in-memory database)
e2e/                              Playwright browser tests against a disposable Docker stack
scripts/                          run-e2e.ps1, enable-git-hooks.ps1
compose.yaml                      local development stack (web 4200, API, PostgreSQL)
docker-compose.prod.yml           production stack for Coolify (see docs/deployment.md)
docs/                             intent, roadmap, features, architecture, ADRs, guides
```

Add future backend projects under `src/` with a matching project under `tests/`. Put feature code in focused folders or
namespaces (`Inventory/`, `Dispatch/`, `Infrastructure/`), not a catch-all `Helpers/`.

## Commands

Run from the repository root:

```powershell
dotnet restore DroneAid.Barcelona.sln   # restore NuGet dependencies
dotnet build DroneAid.Barcelona.sln     # compile API and tests
dotnet test DroneAid.Barcelona.sln      # unit + integration tests
dotnet format DroneAid.Barcelona.sln    # apply .NET formatting
docker compose up --build               # web (http://localhost:4200), API, PostgreSQL
cd src/droneaid-barcelona-web; npm ci; npm run build   # frontend build
cd src/droneaid-barcelona-web; npm test -- --watch=false --browsers=ChromeHeadless   # Angular unit tests
./scripts/run-e2e.ps1                   # browser e2e on a disposable stack (Docker required), see docs/testing.md
```

Copy `.env.example` to `.env` and set the local database password before using Docker Compose. Full local gate =
`/verify`.

## Non-negotiable rules

1. **The API owns the rules.** Authorization, validation, workflow rules and all database access live in ASP.NET Core.
   Angular never reaches the database and calls the API only through the `/api` route (no hard-coded hosts).
2. **Only the web service is public.** The API and PostgreSQL are never exposed directly; only ports 80/443 are public.
3. Secrets never in git (`.env`, `.env.prod`, passwords, tokens, signing keys). Only `*.example` files are committed.
4. There is no built-in account: the first administrator comes from `ADMIN_USERNAME`/`ADMIN_PASSWORD` (`.env` locally,
   secrets in Coolify). Never commit them or write a password in code, tests or docs. Every API endpoint needs a session
   unless it says `[AllowAnonymous]` (see [ADR-0005](docs/decisions/0005-authentication-sessions.md)).
5. **Responsive**: all user-facing work is usable on phone, tablet, laptop and desktop; verify each width.
6. User-facing text goes through the translation files (English, Ukrainian, Spanish, Catalan), never hard-coded.
7. Keep nullable-reference and analyzer warnings fixed rather than suppressed without an explanation.
8. Use the domain vocabulary of the feature specs exactly.

## Definition of done

- [ ] Behavior matches the spec in `docs/features/`; scope = one issue, its acceptance criteria met; PR says `Closes #N`
- [ ] Tests added/updated (unit, integration for endpoints/DB, Playwright for visible flows) — every bug fix has a
      regression test
- [ ] `dotnet build`, `dotnet test`, `dotnet format --verify-no-changes`, and the Angular `npm run build` and tests pass
- [ ] Docs updated in the same change: the matching `docs/features/` spec (create one and add it to `docs/README.md`
      if none exists), `docs/architecture/` for system design, an ADR if a decision was made
- [ ] Checked at phone, tablet, laptop and desktop widths for UI changes
- [ ] No new package without a reason stated in the PR

## Documentation maintenance

Documentation is part of the change. Never leave implemented behavior documented as planned. Feature specs include the
workflow, permissions, key rules and open decisions. Status is tracked in GitHub issues (milestones = stages); add newly
discovered work as an issue. `docs/TODO.md` is a historical checklist and is no longer the tracker. Open decisions go to `docs/open-questions.md`; an answered one becomes an ADR.

## Workflow with skills and agents

- `/implement-feature #N` — issue → plan → tests → code → verify → docs. Default entry point for approved work.
- `/product-discovery` — clarify an unclear idea into a feature spec before code exists.
- `/verify` — full local quality gate. `/verify-local-stack` — start and check the Docker stack without deleting data.
- `/review-change` — review a change before handoff. `/adr` — record a decision.
- Agents: `product-reviewer` (brainstorm or review an idea before code), `architecture-reviewer`, `test-engineer`,
  `frontend-reviewer`. Built-in: `/code-review`, `/security-review`,
  `/simplify`.
- Optional `.githooks/pre-commit` (enable with `scripts/enable-git-hooks.ps1`).
- Guide for humans: [docs/ai-workflow.md](docs/ai-workflow.md).

## Commits and pull requests

Concise, imperative commit messages (`Add inventory reservation validation`); each commit narrowly scoped. PRs explain
the change and motivation, link the issue (`Closes #N`), list the validation performed, and include screenshots or API
examples for visible or contract changes. Do not merge with failing builds or unresolved review comments.

## Gotchas

- Do not commit `bin/`, `obj/`, coverage output, NuGet packages, `.env` files, or test-result directories.
- Most integration tests use an in-memory database, which skips the PostgreSQL migrations. The tests under
  `tests/.../IntegrationTests/Postgres/` and the e2e suite cover those against real PostgreSQL; the former are skipped
  locally unless `DRONEAID_TEST_POSTGRES` is set (see docs/testing.md), but always run in CI.
- Never run `docker compose down -v` on the development stack: it deletes the database volume.
- Caddy serves `index.html` with `no-cache`; hashed JS/CSS are cached for a year — keep that split when editing the
  `Caddyfile`.
- `POSTGRES_PASSWORD` is stored in the volume on the first start; changing it later has no effect.
