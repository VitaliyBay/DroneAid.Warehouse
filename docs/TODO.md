# Repository To-Do

> **Status now lives in GitHub issues.** Every open item below is migrated to an issue (`#N`) under the stage
> [milestones](https://github.com/VitaliyBay/DroneAid.Warehouse/milestones); close the issue from its PR (`Closes #N`).
> This file is kept as a historical checklist; add new work as an issue, not here.

This is the living checklist for work needed to turn the documented plan into a
safe, usable DroneAid Warehouse application. Check off an item only when the
work is completed and validated; add newly discovered work in the relevant
section.

## MVP: drone registry

Spec: `features/drone-registry-mvp.md`.

- [x] Confirm MVP statuses (Available, In testing, Needs repair, Unavailable)
  and whether the drone code is editable after creation. (#1)
- [x] Add drone, component, issue, and flight-video data model and API
  (create, list with search/filter, detail, edit), with tests.
- [x] Seed default component lists for Analog and Digital types (reused from
  the existing build configurations).
- [x] Build the responsive list, filters, create form, and detail/edit pages.
- [x] Reduce the signed-in workspace to the registry; inventory/request screens
  are removed from the UI (their API remains for post-MVP).
- [x] Define the app style (`architecture/design-system.md`) and add global
  tokens and shared classes in `src/styles/`.
- [x] Apply the design system to the login and registry screens.
- [x] Use the invoice models (`PI2026002821`) as the default Analog and Digital
  components (`features/drone-component-catalog.md`).
- [x] Add a top-view drone diagram to the detail page, then remove it (judged
  unattractive) and show details and flight videos above the components.
- [x] Decide whether the servo kit, GPS, and a standard battery join the default
  component lists. (#2)
- [x] Find a drone by scanning its QR code, barcode or printed text code (OCR) on Android and iPhone
  (`features/drone-code-scanning.md`).
- [x] Test code scanning (including printed-text OCR accuracy) with real Android and iPhone cameras over HTTPS
  (automated tests use a fake camera and uploaded images). (#3)
- [ ] Add Angular unit tests and browser end-to-end tests for the registry
  (unit tests exist for the scan code parsing; end-to-end tests
  now cover the registry; more Angular unit tests are still open). (#4)
- [x] Verify the registry on tablet, laptop, and desktop viewports (phone and
  one tablet-width pass done manually). Original item: verify the registry on phone, tablet, laptop, and desktop viewports. (#5)

- [x] Add Ukrainian, Spanish, and Catalan support (`features/localization.md`).
- [x] Have native speakers review the Ukrainian, Spanish, and Catalan texts. (#6, reviewed by the owner on 2026-12-20; later corrections are handled as they come up)
- [ ] Add automated checks for translations (key parity is compile-time
  checked; add unit tests for plural and date formatting). (#7)

## Product and feature decisions

These items belong to the post-MVP roadmap.

- [ ] Confirm the detailed part and model choices for the initial Digital and
  Analog drone configurations. (#8)
- [ ] Decide the authentication method, donor-access model, and administrator
  multi-factor authentication requirements. (#9)
- [ ] Finalize roles, permissions, and what information donors may see. (#10)
- [ ] Agree the drone-status workflow, approver rules, and handling of failed,
  cancelled, retired, or reworked drones. (#11)
- [ ] Define initial component categories, serial/batch tracking, and stocktake
  process. (#12)
- [ ] Define assembly-guide format, issue severities, and evidence needed to
  resolve an issue. (#13)

## Feature documentation to create

- [x] Quality control inspection and approval (documented in
  `features/quality-flight-and-delivery.md`).
- [x] Flight-test records and failure handling (documented in
  `features/quality-flight-and-delivery.md`).
- [x] Shipment, recipient confirmation, and delivery tracking (documented in
  `features/quality-flight-and-delivery.md`).
- [ ] Donations and donor-facing progress updates. (#14)
- [ ] Notifications and reminders. (#15)
- [ ] Reporting and operational dashboards. (#16)

## Application foundation

- [x] Add repository-local Claude Code skills and an optional pre-commit validation
  hook.
- [x] Create the Angular frontend workspace and ASP.NET Core API solution.
- [x] Create the initial PostgreSQL user schema for local development.
- [x] Replace development database initialization with versioned EF Core
  migrations before production. (#17)
- [ ] Implement authentication, role-based authorization, and audit logging. (#18)
- [x] Add Dockerfiles and a Docker Compose setup for web, API, and database.
- [x] Configure local environment-based database credentials without committing
  the `.env` file.
- [x] Implement the first component-inventory slice: predefined Digital and
  Analog configurations, drone-request workflow, build-capacity calculation,
  audited component receipts and adjustments, and responsive workspace view.
- [x] Accept readable enum values, such as request priority `Normal`, in MVC
  API request payloads.
- [x] Establish API error handling, validation, logging, and health checks. (#19)
- [ ] Add drone-specific component reservations, releases, and installation
  records after build configurations and drone records are available. (#20)

## Quality and user experience

- [x] Add initial automated unit tests for password hashing and login behavior.
- [x] Add API integration tests (in-memory database) and browser end-to-end
  tests (Playwright against a disposable Docker stack); see `testing.md`.
- [x] Add database-backed integration tests against real PostgreSQL (the
  in-memory provider skips the SQL migrations). (#21)
- [x] Set formatting, linting, static analysis, and test checks in CI (run the
  .NET, Angular, and `scripts/run-e2e.ps1` suites on every push). (#22)
- [ ] Verify all core workflows on phone, tablet, laptop, and desktop viewports. (#23)
- [x] Review accessibility: keyboard operation, labels, focus, contrast, and
  readable error messages. (#24)
- [ ] Define privacy, retention, and deletion rules for donor, recipient, and
  shipment data. (#25)
- [ ] Choose an organization-owned evidence-link provider, define access and
  retention rules, and verify backup/recovery for linked flight videos and
  attachments. (#26)

## Deployment and operations

- [ ] Verify the Docker Compose stack end-to-end with Docker Desktop running:
  sign in through the browser and confirm PostgreSQL contains the seeded user. (#27)
- [x] Prepare a Coolify-ready production compose file and deployment guide
  (`docker-compose.prod.yml`, `docs/deployment.md`, ADR-0001); the first
  real deploy on the Contabo VPS is still to be done and verified.
- [ ] Choose the host, deployment region, domain name, and production owner. (#28)
- [ ] Configure HTTPS, firewall rules, and least-privilege server access. (#29)
- [ ] Automate encrypted off-host PostgreSQL backups and test restoration. (#31)
- [ ] Set up monitoring, error reporting, and an incident-response contact. (#33)
- [ ] Create a staging environment and a documented deployment/rollback process.
 (#35)