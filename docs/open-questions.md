# Open questions

When one is decided, record it as an ADR in [decisions/](decisions/) and move it to "Decided".

## Open

| # | Question | Needed by | Notes |
|---|---|---|---|
| Q1 | Administrator MFA | Before public use | Method and donor model are decided ([ADR-0005](decisions/0005-authentication-sessions.md)); MFA comes in its own change |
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
| Q2 | Roles, permissions, and what information donors may see | Four roles (super administrator, mentor, mentor view-only, donor) built from permissions, with per-account exceptions — [ADR-0006](decisions/0006-roles-and-permissions.md); donors see one drone through a link and a passcode — [ADR-0005](decisions/0005-authentication-sessions.md), [ADR-0007](decisions/0007-donor-links.md) |
| Q1a | Authentication method and donor-access model | Passwords checked by the API with server-side sessions in an HttpOnly cookie; donors have no accounts, they use a link plus a passcode — [ADR-0005](decisions/0005-authentication-sessions.md) |
| Q5 | Do the servo kit, GPS, and a standard battery join the default component lists? | Servo kit in the Digital list (already there), no GPS by default, battery stays as a slot without a model — [ADR-0002](decisions/0002-default-components.md) |
