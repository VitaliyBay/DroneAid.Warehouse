# Architecture Decision Records

Short records of significant decisions: context, decision, consequences. Write one (skill: `/adr`) when you:

- choose the hosting, deployment approach or another operational platform,
- add a framework/library that shapes the codebase (auth provider, ORM change, UI kit, OCR engine),
- change the architecture or the API/database boundaries in [architecture/README.md](../architecture/README.md),
- decide an open question from [../open-questions.md](../open-questions.md),
- change a public API contract that other clients rely on.

Never edit an accepted ADR's decision; supersede it with a new one.

| ADR | Title | Status |
|---|---|---|
| [0001](0001-hosting-contabo-coolify.md) | Hosting: Contabo VPS with Coolify | Proposed |
| [0002](0002-default-components.md) | Default component lists: servo yes, GPS no, battery stays | Accepted |
| [0003](0003-drone-code-and-statuses.md) | Drone code is editable; statuses follow the order-to-delivery workflow | Accepted (status list extended by 0008) |
| [0004](0004-versioned-ef-migrations.md) | Versioned EF Core migrations replace EnsureCreated | Accepted |
| [0005](0005-authentication-sessions.md) | Sign-in: server-side sessions in an HttpOnly cookie | Accepted |
| [0006](0006-roles-and-permissions.md) | Roles are sets of permissions, with per-account exceptions | Accepted |
| [0007](0007-donor-links.md) | Donors see one drone through a link and a passcode | Accepted |
| [0008](0008-to-assemble-status-and-optional-nickname.md) | To assemble status; the nickname is required from Assembled on | Accepted |
