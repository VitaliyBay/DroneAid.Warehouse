# 0003. Drone code is editable; statuses follow the order-to-delivery workflow

- Status: Accepted
- Date: 2026-12-20

## Context

Open question Q4 asked whether the drone code can be edited after creation and which MVP statuses are final. The MVP
started with four statuses (Available, In testing, Needs repair, Unavailable). Since then the registry replaced them
with the order-to-delivery workflow (#62) and the edit form for code and nickname was built and tested.

## Decision

- **Drone code:** editable after creation. It stays required and unique (compared case-insensitively); the API re-checks
  uniqueness on `PUT /api/drones/{id}` and answers 409 for a duplicate.
- **Statuses:** To order, Assembled, In testing, Needs repair, Awaiting shipment, Shipped, Delivered. The user sets
  them directly with no enforced transitions, and none is final: a status can always be changed. Changing a status
  records the date.
- Enforced transitions, approvers and failed/cancelled/retired drones stay in Q3 (post-MVP).

## Consequences

- No code changes: this records what is built and covered by tests (`edits the code and nickname of a drone`,
  `refuses to change a code to one that another drone has`, `offers the workflow statuses in order`).
- Q4 moves to "Decided" in [open-questions.md](../open-questions.md); issue #1 is closed.
