# Documentation

This directory holds the product documentation for DroneAid Warehouse.

- [Project intent](PROJECT_INTENT.md) describes the mission, lifecycle, users,
  and initial scope.
- [Repository to-do](TODO.md) is the living checklist of product decisions,
  implementation work, and operational readiness tasks.
- [Testing](testing.md) explains the unit, integration, and end-to-end test
  layers and how to run them.
- [Working with AI](ai-workflow.md) explains the repository-local Claude skills, agents,
  issue-based workflow, and optional Git hook.
- [Roadmap](roadmap.md) is the staged plan; status lives in GitHub issues.
- [Open questions](open-questions.md) lists product and operational decisions still to make.
- [Decisions (ADRs)](decisions/README.md) records significant decisions, such as hosting.
- [Conventions](conventions.md) covers coding rules that tooling can't enforce.
- [Design system](architecture/design-system.md) defines the app's visual style,
  derived from the DroneAid.Barcelona brand, and where its tokens and classes live.
- [Architecture](architecture/README.md) defines the Angular, ASP.NET Core,
  PostgreSQL, Docker, and hosting approach.
- [API errors, logging and health](architecture/api-errors-logging-health.md) defines the error shape,
  logging rules and health endpoints.
- [Free deployment options](architecture/free-deployment-options.md) compares
  ways to use the app from anywhere at no cost, with the security steps to take
  first.
- [Deployment](deployment.md) explains deploying the stack to the Contabo VPS with
  Coolify using `docker-compose.prod.yml`.
- [Drone registry (MVP)](features/drone-registry-mvp.md) defines the first
  release: tracking the drones we have, with search, filters, components,
  issues, and flight-test video links. It takes precedence over the feature
  documents below, which describe post-MVP direction.
- [Drone component catalog](features/drone-component-catalog.md) lists the
  default parts, models, and SKUs for Analog and Digital drones.
- [Order list](features/order-list.md) defines the list of parts to buy for
  drones in To order, with printing and PDF.
- [Drone code scanning](features/drone-code-scanning.md) defines finding a drone by
  scanning its QR code or barcode on Android and iPhone.
- [Accessibility](features/accessibility.md) lists the WCAG 2.2 AA rules and how they are tested.
- [Localization](features/localization.md) defines the English, Ukrainian,
  Spanish, and Catalan support, how text is translated, and how to add text.
- [Identification and access](features/identification-and-access.md) defines
  authentication, roles, and permissions.
- [Drone build tracking](features/drone-build-tracking.md) defines the central
  drone record, lifecycle, and status-transition rules.
- [Component inventory and requests](features/component-inventory-and-requests.md)
  defines stock, replenishment, and allocation to a drone build.
- [Assembly guidance and issues](features/assembly-guidance-and-issues.md) defines
  build instructions and mentor-led correction workflows.
- [Quality, flight test, and delivery workflow](features/quality-flight-and-delivery.md)
  defines the required inspections, repairs, evidence links, release gate, and
  shipment records for the internal MVP.

Architecture documentation belongs in `architecture/`; feature specifications
belong in `features/`, with one lowercase hyphenated Markdown file per feature.

Use descriptive lowercase file names with hyphens, for example
`features/component-requesting.md` or `features/flight-test-records.md`.
