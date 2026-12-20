# 0004. Versioned EF Core migrations replace EnsureCreated

- Status: Accepted
- Date: 2026-12-20

## Context

Until now the API created its schema with `EnsureCreated` and three hand-written SQL migrations
(`CREATE TABLE IF NOT EXISTS ...`). Migrations covered only part of the tables, so a database could not be built from
migrations alone, and nothing checked that the model and the SQL agreed. That is not safe for a production database
that has to be upgraded in place ([#17](https://github.com/VitaliyBay/DroneAid.Warehouse/issues/17)).

## Decision

- The schema comes only from EF Core migrations (generated with `dotnet ef migrations add`, with a model snapshot).
  The three old SQL migrations are replaced by one baseline, `InitialCreate`, which creates the full current schema.
- The API applies pending migrations on startup (`Database.MigrateAsync()`), as before.
  `EnsureCreated` stays only for the in-memory database used by the automated tests.
- **Databases from before this change** (created by `EnsureCreated`) already hold every table. At startup
  `LegacyDatabaseAdopter` detects them (the `users` and `drones` tables exist and the baseline is not in
  `__EFMigrationsHistory`), applies the status rework if it had not run, and records the baseline as applied. Data is
  not touched; the schema was verified identical to a database built by the baseline. New databases never take this
  path, and it can be deleted when no pre-migration database remains.
- A unit test (`MigrationsTests`) fails when the model has changes that no migration covers.
- `Microsoft.EntityFrameworkCore.Design` is referenced (build-time only, not shipped) so `dotnet ef` works, with a
  `DesignTimeDbContextFactory` so design-time commands never start the web host or open the database.

## Consequences

- To change the schema: edit the model, run
  `dotnet ef migrations add <Name> --project src/DroneAid.Barcelona.Api`, commit the migration and snapshot. Never edit
  an applied migration. The SDK in `mcr.microsoft.com/dotnet/sdk:10.0` can run it if the local SDK is older.
- The e2e suite builds its database from migrations on real PostgreSQL, so it covers them on every run.
- Seeding (the first administrator from configuration, component catalogue) is still done at startup, not in migrations; #18 replaced the
  seeded test account.
