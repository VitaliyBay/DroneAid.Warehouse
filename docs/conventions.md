# Coding conventions

Formatting and many rules are enforced by tooling (`dotnet format`, analyzers, the Angular compiler). This file covers
what tools can't.

## General

- **Language**: code, comments, docs, commits in English. User-facing text is translated (English, Ukrainian, Spanish,
  Catalan) — see [features/localization.md](features/localization.md); never hard-code a user-facing string.
- Use the domain vocabulary from [PROJECT_INTENT.md](PROJECT_INTENT.md) and the feature specs exactly: one concept = one
  name everywhere (C# class, table, TypeScript type, API route).
- Small, focused changes. No speculative abstractions.
- No `TODO` comment without an item in [TODO.md](TODO.md) or an issue reference.
- Delete dead code; don't comment it out.

## C# / .NET

- Four-space indentation, braces on their own lines, PascalCase for types, public members and methods, camelCase for
  locals and parameters. Domain-specific names (`WarehouseInventoryService`), no abbreviations.
- Nullable reference types and analyzer warnings are fixed, not suppressed without a comment explaining why. CI fails on
  any warning; rules switched off for the whole project (and why) are listed in `.editorconfig`. Angular code is linted
  with ESLint (`npm run lint`); the one rule switched off (OnPush, [#77](https://github.com/VitaliyBay/DroneAid.Warehouse/issues/77)) is noted in `eslint.config.js`.
- Feature code in focused folders/namespaces (`Inventory/`, `Dispatch/`, `Infrastructure/`), not a catch-all `Helpers/`.
- The API owns every business rule, validation and database access. Angular never talks to the database.
- Errors return a stable error `code` (the web app translates it); tests assert the code, not the English message.
  Use the shared `ApiError` type; never return a bare `{ message }`. Do not catch `Exception` in controllers: the global
  handler logs it and answers 500 ([details](architecture/api-errors-logging-health.md)).
- Async all the way, accept and pass `CancellationToken`. No `.Result` / `.Wait()`.
- Logging: message templates, never string interpolation; never log secrets or personal data.
- EF Core: schema changes through versioned migrations (never edit an applied one): change the model, then
  `dotnet ef migrations add <Name> --project src/DroneAid.Barcelona.Api` ([ADR-0004](decisions/0004-versioned-ef-migrations.md)).

## Angular / TypeScript

- Call the API only through the `/api` route (Docker/Caddy proxy); never hard-code a deployment host.
- Every user-facing view works on phone, tablet, laptop and desktop widths, is keyboard operable, and has labelled
  controls and understandable errors.
- Visual values (colors, spacing, type) come from the design tokens in `src/styles/`
  ([design system](architecture/design-system.md)); don't add raw one-off values in components.

## Tests

See [testing.md](testing.md). Every bug fix gets a regression test; tests are deterministic and independent.
