# 0008. To assemble status; the nickname is required from Assembled on

- Status: Accepted
- Date: 2026-12-29

## Context

Drones are registered as soon as they are planned, with a number but no name yet, while the registry required a
nickname for every drone. The status list ([ADR-0003](0003-drone-code-and-statuses.md)) also went straight from To order
to Assembled, so nobody could see that a drone's parts had arrived but it was not assembled
([#87](https://github.com/VitaliyBay/DroneAid.Warehouse/issues/87)).

## Decision

- Add one status, **To assemble**, between To order and Assembled. To order means "not here yet": still to be ordered,
  or on its way.
- The nickname is optional in To order and To assemble and required in every other status. The API enforces it on create
  and update (`drone.nickname.required`). A missing nickname is stored as `NULL`, never as a placeholder.
- The rest of ADR-0003 stays: the user sets any status directly, with no enforced transitions. This is a required field
  per status, not a transition rule.

## Alternatives

- Only make the nickname optional: smaller, but drones waiting for assembly stay invisible.
- Also add an "Ordered" status: one more status to keep up to date by hand. It can be added later if orders are tracked
  in the app.

## Consequences

- A migration makes the `Nickname` column nullable. Existing drones keep their nickname and status; drones that are
  here but not assembled are moved to To assemble by hand.
- API clients must accept `nickname: null`, donors included, and a new status value.
- The list shows eight status tiles.
