# 0005. Sign-in: server-side sessions in an HttpOnly cookie

- Status: Accepted
- Date: 2026-12-20

## Context

Until now `POST /api/auth/login` only checked a password and returned the user name and role. Nothing remembered the
sign-in and **no endpoint checked anything**: anyone who could reach the server could read and change every drone
([#9](https://github.com/VitaliyBay/DroneAid.Warehouse/issues/9),
[#18](https://github.com/VitaliyBay/DroneAid.Warehouse/issues/18)). Open question Q1 asked for the sign-in method,
the donor-access model and administrator MFA.

## Decision

- **Method for internal users** (administrators and mentors): user name and password, checked by the API. Passwords
  are hashed with PBKDF2-SHA512 (600 000 iterations, per-user salt; unchanged).
- **Session:** after a sign-in the API creates a row in `user_sessions` and sets a random 256-bit token in the cookie
  `da_session`: `HttpOnly` (scripts cannot read it, so XSS cannot steal it), `SameSite=Strict`, `Secure` everywhere
  except the Development environment (local Docker is plain http), no expiry (a browser-session cookie). Only the
  SHA-256 **hash** of the token is stored, so a database copy cannot be used to sign in.
  Ending a session (sign-out, deactivating the account) is a server-side change and takes effect at once, which a
  self-contained JWT cannot do. The web app keeps nothing about the session in browser storage; it asks
  `GET /api/auth/me` when it starts.
- **Limits:** idle timeout 8 hours (sliding), absolute lifetime 7 days (`Authentication:IdleTimeout`,
  `AbsoluteLifetime`).
- **CSRF:** the cookie is `SameSite=Strict`, and every state-changing call under `/api` must also carry
  `X-Requested-With` (a page on another site cannot add it without a CORS preflight, which the API never allows).
- **Deny by default:** the fallback authorization policy requires a signed-in user. Only login, logout, the health
  endpoints and (in Development) OpenAPI say `[AllowAnonymous]`; an integration test lists exactly those.
- **Lockout:** 5 wrong passwords lock the account for 15 minutes (`MaxFailedAttempts`, `LockoutDuration`). Every
  failure looks the same to the caller (unknown name, wrong password, locked, deactivated: `401 auth.invalid`), and a
  decoy password check keeps the timing alike, so the answer never reveals which names exist.
- **Parallel guesses:** the failed-attempt counter is protected by a concurrency token, so attempts that run at the
  same time cannot all write the same count (a test fires 20 at once against PostgreSQL). Attempts on an account that
  is already locked are logged but not stored in the audit table.
- **Flood protection:** at most 30 sign-in requests a minute in total (`LoginRequestsPerMinute`), answered with
  `429 auth.rateLimited`, because every attempt costs a password hash. Behind the proxy all visitors share one address,
  so this limit is global, not per person.
- **Audit:** `auth_audit_events` records sign-in success and failure, lockouts, refused attempts on a locked account
  and sign-outs, with the account id. The typed user name is never stored (people mistype a password into it), and the
  client IP is not stored yet (behind Coolify's proxy the API cannot see it reliably; revisit with the monitoring work).
- **First administrator and the development account:** the API creates the first administrator from
  `Admin__UserName` and `Admin__Password` (environment, at least 12 characters) when no account with that name
  exists; later changes of the variable do not touch the account. The old `DAB_Test` account is **no longer created**
  and is **deactivated** if it exists in a database (its row is kept).
- **MFA for the administrator:** wanted before public use, not in this change (a separate issue).
- **Donor access** (decided here, built later): donors do not have accounts. A donor opens a link to one drone and
  enters a passcode; see [identification-and-access](../features/identification-and-access.md).

## Consequences

- Every call to the API now needs a session. Tests start from a real session (`TestAuth`), e2e tests from a saved
  browser state (`e2e/global-setup.ts`).
- Running the stack needs `ADMIN_USERNAME` and `ADMIN_PASSWORD` (local `.env`, Coolify secrets); the compose files
  refuse to start without them. See [deployment](../deployment.md) for the checklist.
- Roles are still the single `Administrator` role; the permission model and the donor links follow in separate changes.
- Known weaknesses, to fix before public use: someone who knows the administrator's name can keep that account locked
  (5 requests every 15 minutes), and the flood limit is global
  ([#82](https://github.com/VitaliyBay/DroneAid.Warehouse/issues/82), needs the real client address). Also not covered
  yet: password change and reset, MFA, deleting old sessions and audit events (retention is part of
  [#25](https://github.com/VitaliyBay/DroneAid.Warehouse/issues/25)).
