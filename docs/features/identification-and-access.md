# Feature: Identification and Access

> **Status:** authentication, sessions, roles, permissions and the accounts screen are implemented
> ([ADR-0005](../decisions/0005-authentication-sessions.md), [ADR-0006](../decisions/0006-roles-and-permissions.md)).
> The donor links are implemented too ([ADR-0007](../decisions/0007-donor-links.md)).

## Goal

Ensure that each action in DroneAid Warehouse is performed by an identifiable
person with an appropriate role. The feature protects sensitive donor,
recipient, and shipment information while allowing community volunteers to do
their assigned work.

## Original role ideas

These were the first ideas. The roles that are being built first are in "Roles and permissions" below; the rest
are decided when their features exist.

| Role | Primary access |
| --- | --- |
| Administrator | Manage users, roles, and all records; resolve access issues. |
| Warehouse / logistics coordinator | Manage component allocation and shipment updates. |
| Builder | View assigned builds, components, and assembly guidance; record build progress. |
| Mentor / quality controller | View relevant builds; create and resolve assembly or quality findings. |
| Flight-test staff | View approved drones; submit and review flight-test results. |
| Donor | Superseded: donors get a link and a passcode for one drone, not an account (see "Donor links"). |

A person may hold more than one operational role. Permissions must be granted
by role, not by a user's job title alone. The application should deny access by
default when no permission has been assigned.

## Core workflow

1. An invited user opens the application and signs in using an approved
   identity method.
2. On first access, an administrator assigns one or more roles.
3. The application shows the user only the functions and records permitted by
   those roles.
4. A user can sign out at any time. Administrators can deactivate an account,
   immediately preventing new access while preserving the audit record.
5. Material actions—such as changing drone status, recording a defect, or
   confirming delivery—store the acting user's identity and time.

## Requirements

- Require authentication for all non-public pages and API endpoints.
- Use unique accounts; do not share community logins.
- Allow an administrator to invite, activate, deactivate, and assign roles to
  internal users.
- Do not provide donor-facing accounts or progress pages in the MVP. When the
  deferred donor role is introduced, it must not expose other donations, build
  notes, recipient contact details, or internal issue records.
- Protect personal and delivery data with least-privilege access.
- Record sign-in-related administration events and changes to roles or account
  status in an audit trail.
- Present clear messages for unauthorized access without exposing protected
  information.

## Authentication (implemented, [ADR-0005](../decisions/0005-authentication-sessions.md))

- `POST /api/auth/login` checks the user name and password (PBKDF2) and starts a server-side session; the browser
  receives a random token in the HttpOnly, SameSite=Strict cookie `da_session` (Secure outside Development). Only the
  token's hash is stored (`user_sessions`).
- `GET /api/auth/me` tells the web app who is signed in (it cannot read the cookie); `POST /api/auth/logout` ends the
  session on the server.
- **Every other endpoint requires a session** (deny by default). Unsigned calls get `401 auth.required`; state-changing
  calls without the `X-Requested-With` header get `400` (CSRF defence).
- A session ends after 8 hours without use, or 7 days after sign-in, or at once when the account is deactivated or the
  user signs out. A request that finds the session ended sends the web app back to the sign-in page.
- At most 30 sign-in requests a minute are accepted in total (`429 auth.rateLimited`); every attempt costs a password hash.
- 5 wrong passwords lock the account for 15 minutes (also when they arrive in parallel). Every failure answers `401 auth.invalid`, so it does not reveal
  whether a name exists, is locked or is deactivated.
- Sign-ins, failures, lockouts and sign-outs are recorded in `auth_audit_events` (account id and time; never the typed
  name or the password).
- **First administrator:** created from `Admin__UserName` / `Admin__Password` (environment) on the first start when no
  account with that name exists. There is no built-in account; the old `DAB_Test` account is deactivated if found.

Not built yet: MFA for administrators (required before public use), per-IP throttling and a
lockout that cannot keep the only administrator out ([#82](https://github.com/VitaliyBay/DroneAid.Warehouse/issues/82)),
cleanup of old sessions and audit events (retention: [#25](https://github.com/VitaliyBay/DroneAid.Warehouse/issues/25)).

## Roles and permissions (implemented, [ADR-0006](../decisions/0006-roles-and-permissions.md))

Permissions are small and explicit: `drones.view`, `drones.edit`, `stock.view`, `stock.manage`, `users.manage`,
`donor-links.manage`, `order-list.view`; a **role is a set of permissions**; access is denied unless a
permission grants it. Every endpoint declares the permission it needs. The roles:

| Role | Can do |
|---|---|
| **Super administrator** | Everything, including creating accounts, deactivating them, changing roles and giving or taking away single permissions per account, and resetting passwords. |
| **Mentor** | See all drones; add and edit drones; create, renew, revoke and re-password donor links; see the warehouse (stock, requests, build capacity) without changing it. |
| **Mentor (view only)** | See all drones and the warehouse; change nothing. |
| **Donor** | No account. Opens a link to **one** drone, enters the passcode, and sees only that drone (code, nickname, type, status, components, test videos). Cannot see the list of drones, the warehouse, or internal issues and notes. |

- A role can be adjusted for one account by the super administrator (extra permissions granted or removed); the
  account's effective permissions are shown on the accounts screen. A super administrator always has everything.
- Only the super administrator has the [order list](order-list.md) (`order-list.view`) by default; it can be given to
  single accounts.
- Mentors and the super administrator manage donor links (`donor-links.manage`); the view-only mentor does not.
- Warehouse (stock, requests, build capacity): changed only by the super administrator (`stock.manage`); both mentor
  roles can view it.
- Changes to a role, a permission or the active flag take effect on the person's next request (no new sign-in).

### Accounts screen (`/accounts`, `users.manage`)

- Lists every account with its role, state (deactivated, locked, temporary password) and effective permissions.
- **Add an account:** user name (3–100 letters, digits or `. _ @ + -`, unique ignoring case) and role. The answer shows
  a one-time **temporary password** (16 characters); it is stored only as a hash and cannot be looked up later.
- **Edit:** change the role, activate or deactivate, and tick or untick single permissions (changing the role starts
  again from that role's permissions). **Reset password:** a new temporary password; the person is signed out
  everywhere and any lockout ends.
- Rules: nobody can deactivate or demote their own account, and the last active super administrator cannot be demoted
  or deactivated.
- Everything is written to the audit trail (`auth_audit_events`: `UserCreated`, `UserUpdated`, `PasswordReset`,
  `PasswordChanged`, with who did it and a short description, never a password).

### Changing the password (`/change-password`, any signed-in person)

- A person with a temporary password can do nothing else (the API answers `403 auth.passwordChangeRequired`; the web
  app opens this page) until they choose their own password: at least 12 characters, different from the old one,
  asking for the current one. Their other sessions end.

## Donor links (implemented, [ADR-0007](../decisions/0007-donor-links.md))

- A mentor (or the super administrator) creates a link for one drone and sets a **passcode** (stored hashed, never
  shown again; it can be changed at any time, and the mentor tells the donor the passcode).
- The link contains a long random token (only its hash is stored). The default validity is **30 days**; it can be
  renewed from the account of a user who may manage donor links, and a link can be revoked.
- The donor opens the link, enters the passcode and gets a short session (about 2 hours) that is valid for that one
  drone only. 5 wrong passcodes block the link for 15 minutes. A wrong passcode, an expired link and a revoked link all
  look the same to the visitor.
- The donor page is a separate, narrower view served from its own API route; it never exposes internal issues, notes
  or other drones.

### How it works

- On the drone's page, a person with `donor-links.manage` sees **Donor links**: create (own passcode or a generated
  one, valid 1–365 days, default 30), renew, change passcode, revoke. The link address and the passcode are shown **once**
  after creating; they cannot be looked up later (a lost link means a new link).
- The donor opens `/donor/{token}`, enters the passcode and sees the drone: code, nickname, type, status, components,
  test videos and when the link ends. The donor session lasts 2 hours and works only for that drone, through the cookie
  `da_donor` (sent only to `/api/donor`). The donor has no menu and no way to other pages.
- Every refusal (wrong passcode, unknown, expired, revoked or blocked link) is the same `donor.invalid`. 5 wrong passcodes
  block the link for 15 minutes; a new passcode lifts the block.
- The address is secret: no Referer is sent to other sites and search engines are told not to index (`Referrer-Policy`,
  `X-Robots-Tag` in the Caddyfile).
- The audit trail records creation, renewal, revocation, passcode changes, donor access and blocks (link id only).

## Requirements

- Require authentication for all non-public pages and API endpoints.
- Use unique accounts; do not share community logins.
- Allow the super administrator to create, deactivate and re-role accounts.
- Protect personal and delivery data with least-privilege access.
- Record sign-in related events and changes to roles or account status in an audit trail.
- Present clear messages for unauthorized access without exposing protected information.

## Later roles

The roles in the original table (warehouse coordinator, builder, quality controller, flight-test staff)
are still ideas; what each of them may do is decided when the matching features are built.
