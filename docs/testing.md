# Testing

Four layers of automated checks protect the application. Run all of them before
merging a change; each is fast enough to run often.

| Layer | What it proves | Where | Command |
| --- | --- | --- | --- |
| API unit tests | Controller and helper logic in isolation | `tests/DroneAid.Barcelona.Api.Tests` | `dotnet test DroneAid.Barcelona.sln` |
| API integration tests | The real HTTP contract: routing, JSON, status codes, error codes, validation, seeding | `tests/DroneAid.Barcelona.Api.IntegrationTests` | `dotnet test DroneAid.Barcelona.sln` |
| Angular unit tests | Scan code parsing and OCR text matching, the 180° picture rotation used for upside-down labels, drone code prefix, status helpers, translations and `I18nService` (plural, date, time-ago, errors), `DroneService` requests, `AuthService` and its guard, the component rows and editor, the drone form (prefix, scanned code, duplicate nickname, save) | `src/droneaid-barcelona-web/src/**/*.spec.ts` | `npm test -- --watch=false --browsers=ChromeHeadless` (from the web folder) |
| End-to-end tests | The whole system in a real browser: web, API, and PostgreSQL | `e2e/` (Playwright) | `./scripts/run-e2e.ps1` |

## API integration tests

- `ApiFactory` starts the real application with `WebApplicationFactory<Program>`
  and replaces PostgreSQL with an isolated in-memory database, so no Docker is
  needed and every test starts from the same seeded state (the test administrator,
  component catalogue). Clients are signed in as that administrator through a real session
  (`TestAuth`); `CreateAnonymousClient()` is the visitor who has not signed in.
- Tests call endpoints over HTTP and assert status codes, stable error `code`
  values (the web app translates these), and response shapes. They cover health,
  login, every `api/drones` endpoint, and the `api/inventory` endpoints.
- `AuthorizationTests` calls **every endpoint as every role** (and with per-account exceptions) and compares the
  forbidden ones with the permission each endpoint declares; another test fails when an endpoint names no permission.
  A new endpoint therefore needs a line in its endpoint table. `DonorLinksTests` covers donor links (hashes only stored, the narrow view, identical refusals, block and renewal, sessions, audit). `AccountsTests` covers accounts, temporary passwords,
  password change, reset and the audit trail.
- The in-memory provider does not enforce PostgreSQL specifics (migrations,
  column types, unique indexes). `Postgres/` in the same project runs against a
  **real PostgreSQL** instead: the migrations on a new database, adoption of a
  database from before versioned migrations (data kept, refusal when a table is
  missing, two instances at once), and the API's duplicate-code rule enforced by
  the database. Each test creates and drops its own database.
  Set `DRONEAID_TEST_POSTGRES` to an administrator connection string to run
  them; without it they are skipped locally, but never in CI (CI starts a
  PostgreSQL service):

  ```powershell
  docker run -d --rm --name droneaid-test-pg -p 5433:5432 -e POSTGRES_PASSWORD=test postgres:17-alpine
  $env:DRONEAID_TEST_POSTGRES = 'Host=localhost;Port=5433;Username=postgres;Password=test'
  dotnet test DroneAid.Barcelona.sln
  docker stop droneaid-test-pg
  ```
- Add a test here for every new endpoint or error code, and a regression test for
  every bug fix (see `CultureIndependenceTests` for an example).

## End-to-end tests

`./scripts/run-e2e.ps1` builds and starts a **disposable** Docker stack as the
Compose project `droneaid-e2e` (web on `http://localhost:4210`, its own database
volume), waits for the API, runs the Playwright tests, and then deletes the stack
and its data. The development stack on port 4200 and its database are never
touched, so it is safe to run while `docker compose up` is running.

```powershell
./scripts/run-e2e.ps1                                         # everything, then clean up
./scripts/run-e2e.ps1 -PlaywrightArgs '-g','scanning'         # only tests matching "scanning"
./scripts/run-e2e.ps1 -PlaywrightArgs '--headed'              # watch the browser
./scripts/run-e2e.ps1 -KeepStack                              # leave the stack up to debug
./scripts/run-e2e.ps1 -NoStack                                # reuse a running stack (E2E_BASE_URL)
./scripts/run-e2e.ps1 -Down                                   # remove a kept stack
```

Requirements: Docker Desktop running, Node.js (24 or newer; Angular 22 needs 22.22.3+, 24.15+ or 26+), and Google Chrome (Playwright uses
the installed Chrome; set `E2E_BROWSER_CHANNEL` to use another channel). The first
run installs the packages in `e2e/`. After a failure, open the report with
`npx playwright show-report` from `e2e/` (screenshots and traces are kept for
failed tests).

What the suite covers:

- **Authentication:** redirect when signed out, wrong password, required fields,
  sign in and sign out.
- **Registry:** create a drone with the default components, duplicate-code
  rejection, required fields, search and filters, status change, issues,
  flight-video links (https only).
- **Code scanning:** a generated QR image uploaded through the photo fallback
  opens the drone (plain code and link forms), so does a printed text code, also upside down, unknown codes offer to add the
  drone, photos without a code show a message, and Chrome's fake camera proves
  the live scanner starts. Real phone cameras are tested by hand (see below).
- **Order list:** totals follow the ticked drones, the warning for drones without components, the print view, and the
  permission given to one account.
- **Responsive and language:** no horizontal scrolling at phone, tablet, laptop,
  and desktop widths on the list, the detail page, the order list and the add-drone form with its
  components editor; the status tiles fill one row on laptop and desktop (four
  per row on tablet, two on phones); language switching and persistence.

Rules for writing end-to-end tests:

- Create the data a test needs through the API (`createDroneViaApi`) with a
  unique code (`uniqueCode`); never rely on existing rows. Tests run in parallel.
- Use roles, labels, and element ids rather than CSS classes where possible.
- Sign in through the form only in the authentication tests; other tests use
  `signInQuietly`.
- Keep one behavior per test and make it independent of the others.

## Continuous integration

`.github/workflows/ci.yml` runs on every pull request and every push to `main`; all four jobs must pass:

| Job | What it checks |
|---|---|
| Backend (.NET) | `dotnet format`, build with **static analysis** (the "Recommended" analyzer set, configured in `Directory.Build.props` and `.editorconfig`; in CI every warning is an error), NuGet vulnerability check, unit and integration tests including the real-PostgreSQL ones |
| Frontend (Angular) | **ESLint** (`npm run lint`), `npm audit` for production dependencies (high severity), unit tests, production build |
| Production images | `docker compose -f docker-compose.prod.yml build` |
| End-to-end (Playwright) | Type-checks the tests, then `scripts/run-e2e.ps1` (disposable Docker stack, real Chrome); the report is kept as an artifact when it fails |

To reproduce the static analysis locally: `$env:CI='true'; dotnet build DroneAid.Barcelona.sln` (warnings become errors) and
`npm run lint` in `src/droneaid-barcelona-web`. The vulnerability checks use public advisory databases, so a new advisory
can turn a pull request red without any change in it: update the package (or record why it is safe) rather than
disabling the step.

## Manual check on real phones

Automated tests cannot use a real phone camera. Before a release, on an Android
phone (Chrome) and an iPhone (Safari), open the app over HTTPS, select **Scan
code**, allow the camera, and scan a printed or on-screen QR code of a drone
code and a printed text code (upright and upside down). Also try **Scan from
photo**. A quick way to get an HTTPS address for the phones is a temporary
`cloudflared tunnel --url http://localhost:4200` on the development stack;
stop it afterwards.

Last full check: 2026-12-20 on an Android phone (Chrome) and an iPhone (Safari)
over HTTPS. QR codes, printed text codes (also upside down) and **Scan from
photo** all worked.

## Not covered yet

- Browser tests on browsers other than Chrome.
- Visual regression snapshots; accessibility with a real screen reader (see [accessibility](features/accessibility.md)).
