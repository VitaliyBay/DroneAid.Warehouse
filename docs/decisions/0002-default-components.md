# 0002. Default component lists: servo yes, GPS no, battery stays

- Status: Accepted
- Date: 2026-12-20

## Context

Open question Q5 asked whether the servo kit, the GPS module and a standard battery join the default component lists
of the Analog and Digital drone types ([drone-component-catalog](../features/drone-component-catalog.md)). The
invoice includes a servo kit and a single GPS module (one unit for four drones). No battery model is on the invoice.

## Decision

- **Servo kit:** part of the Digital default list (Emax ES3054 metal-gear servo kit, quantity 1). It was already added
  with the invoice models (#61), so no code change is needed.
- **GPS:** not a default. It is added to a drone by hand when that drone needs it.
- **Battery:** stays as it is today: a default "Battery" slot (quantity 1) with no model, chosen per drone.

## Consequences

- No code, migration or translation changes. The defaults in `DroneBuildConfigurations` already match this decision.
- The catalog spec no longer lists these three items as open decisions.
- Q5 moves to "Decided" in [open-questions.md](../open-questions.md).
