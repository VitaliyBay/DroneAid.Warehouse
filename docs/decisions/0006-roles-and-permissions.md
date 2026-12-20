# 0006. Roles are sets of permissions, with per-account exceptions

- Status: Accepted
- Date: 2026-12-20

## Context

After [ADR-0005](0005-authentication-sessions.md) every endpoint needs a session, but every signed-in person could do
everything: one role ("Administrator") and no checks beyond "signed in". The community needs a super administrator who
manages accounts, mentors who add and change drones, mentors who may only look, and (next change) donors with a link
to one drone. Open question Q2 asked how rights are modelled.

## Decision

- **Permissions are the unit of authorization.** An endpoint asks for exactly one permission
  (`[Authorize(Policy = Permissions.X)]`): `drones.view`, `drones.edit`, `stock.view`, `stock.manage`,
  `users.manage`. A role is a fixed set of permissions (`Roles`): **SuperAdmin** (all), **Mentor**
  (`drones.view`, `drones.edit`, `stock.view`), **MentorViewer** (`drones.view`, `stock.view`). The warehouse (stock,
  requests, build capacity) can be changed only with `stock.manage`, which only the super administrator has.
  `donor-links.manage` (mentor and super administrator, see [ADR-0007](0007-donor-links.md)) was added with the donor links.
- **Per-account exceptions.** The super administrator can give one account extra permissions or take some of its
  role's permissions away (`users.ExtraPermissions`, `users.RemovedPermissions`). The effective set is
  *role + extra − removed*. A super administrator always has everything: its exceptions are ignored, so the system
  cannot lose the ability to manage accounts.
- **Deny by default.** The fallback policy still requires a signed-in user; a permission policy requires the permission
  claim. An integration test fails when an `api/` endpoint (other than sign-in) names no permission, and a matrix test
  calls every endpoint as every role.
- **Always current.** The session handler reads the account on every request and builds the permission claims from it,
  so a changed role or exception, and a deactivation, take effect on the next request without signing in again.
- **Accounts.** Only a person with `users.manage` creates accounts. The API generates a **temporary password**
  (16 characters, no look-alike letters) that is returned once in the create (or reset) answer and stored only as a
  hash. `MustChangePassword` is set; until the person changes it, every endpoint except `GET /api/auth/me`,
  `POST /api/auth/change-password` and sign-out answers `403 auth.passwordChangeRequired`. Changing the own password
  needs the current one, at least 12 characters, ends the account's other sessions and clears the flag. A reset by the
  administrator ends all sessions, clears a lockout and sets the flag again.
- **Guard rails.** Nobody can deactivate or demote their own account or reset their own password through the accounts
  screen, and the last active super administrator cannot be demoted or deactivated (changing a super administrator
  also touches the other ones' concurrency tokens, so two of them demoting each other at once cannot both succeed).
  **Only a super administrator may create, promote, edit, deactivate or reset a super administrator**, and a person who
  only holds `users.manage` as an exception can grant others only permissions they have themselves, never
  `users.manage` (`403 user.superAdminOnly`). Deactivating an account removes its sessions.
- **Audit.** Creating, changing and resetting accounts and changing one's own password are written to
  `auth_audit_events` with the account, the acting account and a short description (role and permission changes; never
  a password).
- **Migration.** The earlier role value `Administrator` becomes `SuperAdmin` in the migration (data kept, reversible).
  Unknown role values have no permissions.

## Consequences

- Adding a feature means adding a permission (and putting it into the roles that should have it), not a new role check.
- The web app hides what the person may not do, using the permissions from `GET /api/auth/me`; this is convenience
  only, the API checks every call.
- A permission set is not narrower than a role for the super administrator by design; "everything except one thing"
  needs a new role.
- Password rules are length only (12+), no complexity rules; MFA for the super administrator remains a separate task.
