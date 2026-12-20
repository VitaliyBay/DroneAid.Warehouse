# Open questions

When one is decided, record it as an ADR in [decisions/](decisions/) and move it to "Decided".

## Open

| # | Question | Needed by | Notes |
|---|---|---|---|
| Q1 | Authentication method, donor-access model, administrator MFA | Before public use | The API has no access control yet; see [identification-and-access](features/identification-and-access.md) |
| Q2 | Roles, permissions, and what information donors may see | Before public use | |
| Q3 | Drone-status workflow beyond the MVP statuses, approver rules, failed/cancelled/retired/reworked drones | Post-MVP | [drone-build-tracking](features/drone-build-tracking.md) |
| Q6 | Component categories, serial/batch tracking, stocktake process | Post-MVP | [component-inventory-and-requests](features/component-inventory-and-requests.md) |
| Q7 | Assembly-guide format, issue severities, evidence needed to resolve an issue | Post-MVP | [assembly-guidance-and-issues](features/assembly-guidance-and-issues.md) |
| Q8 | Privacy, retention and deletion rules for donor, recipient and shipment data | Before public use | |
| Q9 | Organization-owned evidence-link provider (flight videos, attachments), with access, retention and backup rules | Post-MVP | |
| Q10 | Domain name, deployment region, and production owner / incident contact | First deploy | Hosting itself is [ADR-0001](decisions/0001-hosting-contabo-coolify.md) |

## Decided

| # | Question | Decision |
|---|---|---|
| Q0 | Where does it run in production? | Contabo VPS with Coolify — [ADR-0001](decisions/0001-hosting-contabo-coolify.md) (proposed) |
| Q4 | Is the drone code editable after creation, and which MVP statuses are final? | Code is editable (unique); statuses follow the order-to-delivery workflow, set directly, none final — [ADR-0003](decisions/0003-drone-code-and-statuses.md) |
| Q5 | Do the servo kit, GPS, and a standard battery join the default component lists? | Servo kit in the Digital list (already there), no GPS by default, battery stays as a slot without a model — [ADR-0002](decisions/0002-default-components.md) |
