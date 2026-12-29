# Roadmap

Stages; each ends with a usable app.

**Status lives in GitHub, not here.** Every item is a GitHub issue, each stage is a
[milestone](https://github.com/VitaliyBay/DroneAid.Warehouse/milestones), and a PR closes its issue with `Closes #N`.
This file is the high-level plan; don't tick boxes here. The former [TODO.md](TODO.md) items are migrated to issues.

- Open work: [issues](https://github.com/VitaliyBay/DroneAid.Warehouse/issues) · filter by label `area: …`,
  `decision needed`
- Implement one: `/implement-feature #N`
- New work: create an issue from the **Feature** template, assign the stage milestone, then add a line below.

## Stage 1 — Drone registry (MVP)

Spec: [features/drone-registry-mvp.md](features/drone-registry-mvp.md). Drones, components, issues, flight-test video
links, search and filters, code scanning (QR, barcode, printed-text OCR), four languages, responsive UI. Largely done;
remaining work is in [TODO.md](TODO.md#mvp-drone-registry).

## Stage 2 — Public-ready

Authentication, roles and audit log
([features/identification-and-access.md](features/identification-and-access.md)); versioned EF Core migrations; error
handling and health checks; CI; privacy rules; first deployment on Contabo + Coolify
([deployment.md](deployment.md), [ADR-0001](decisions/0001-hosting-contabo-coolify.md)); automated off-host backups.

## Stage 3 — Build workflow

Component inventory and requests, drone build tracking and assembly guidance
([component-inventory-and-requests](features/component-inventory-and-requests.md),
[drone-build-tracking](features/drone-build-tracking.md),
[assembly-guidance-and-issues](features/assembly-guidance-and-issues.md)); an order list of the parts to buy for drones
in To order ([order-list](features/order-list.md)).

## Stage 4 — Quality, flight test and delivery

Quality control, flight-test records, shipment and delivery
([quality-flight-and-delivery](features/quality-flight-and-delivery.md)); donations and donor-facing progress;
notifications; reporting dashboards.
