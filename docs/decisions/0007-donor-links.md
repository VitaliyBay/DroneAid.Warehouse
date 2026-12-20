# 0007. Donors see one drone through a link and a passcode

- Status: Accepted
- Date: 2026-12-20

## Context

Donors want to follow the drone they paid for, but they have no accounts and must never see other drones, the warehouse
or internal issues and notes ([ADR-0005](0005-authentication-sessions.md) decided "no donor accounts"; open question
Q2). Mentors hand donors the access.

## Decision

- **A donor link belongs to one drone** (a drone can have several links). It is a long random token (256 bits) in the
  address `/donor/{token}` plus a **passcode** the mentor tells the donor separately. Both are shown to the mentor
  once, when the link is created; only the token's SHA-256 and the passcode's PBKDF2 hash are stored (`donor_links`).
  The mentor may type a passcode (6 to 100 characters) or let the API make an 8-character one.
- **Validity:** 30 days by default (`Authentication:DonorLinkDefaultDays`), 1 to 365 on request. A mentor can **renew**
  (a new period from now, also for an expired link), **revoke** (final: a revoked link is not renewed) and **change the
  passcode** (ends open donor sessions and lifts a block).
- **Access:** `POST /api/donor/access {token, passcode}` starts a donor session (`donor_sessions`, 2 hours, hashed
  token) in the cookie `da_donor`: HttpOnly, SameSite=Strict, Secure outside Development and **Path=/api/donor**, so the
  browser never sends it to the staff API. `GET /api/donor/drone` returns the narrow view; `POST /api/donor/logout`
  ends the session. The two cookies never open each other's endpoints.
- **Narrow view:** code, nickname, type, status and since when, components (name, detail, quantity), test videos, and
  until when the link works. No issues, no ids, no other drones, nothing from the warehouse.
- **One refusal:** a wrong passcode, an unknown, expired, revoked or blocked link all answer `401 donor.invalid` with the
  same body (a decoy hash keeps the timing alike). 5 wrong passcodes block that link for 15 minutes, even for the
  right passcode; a new passcode lifts the block. Donor checks share one global rate limit (30 a minute,
  `429 auth.rateLimited`; one shared bucket, so a flood can keep donors out for a minute); per-IP limits are [#82](https://github.com/VitaliyBay/DroneAid.Warehouse/issues/82).
- **Permission:** the new `donor-links.manage` (mentor and super administrator; not the view-only mentor) guards the
  link endpoints (`api/drones/{id}/donor-links`, `api/donor-links/{id}/…`). A mentor who may not see a drone's links
  cannot create them.
- **The address is a secret:** the web server sends `Referrer-Policy: no-referrer` (so the video sites a donor clicks
  never receive it) and `X-Robots-Tag: noindex`. The audit trail records link creation, renewal, revocation, passcode
  changes, donor access and blocks with the link id (never the token or passcode).

## Consequences

- Anyone holding both the link and the passcode sees the drone until the link expires or is revoked; the 2-hour
  session limits a stolen cookie, not a shared passcode. Revoke and re-passcode are immediate.
- A donor cannot recover a lost link: the mentor creates a new one (the token is not stored in a readable form).
- `GET /api/donor/drone` also needs the link's token in the header `X-Donor-Link`: a session answers only for the link
  it was made for, so opening link B with a cookie from link A shows the passcode form, not drone A.
- The refusals are alike but not perfectly: an active link with a wrong passcode also writes the counter, so its answer
  is a few milliseconds slower than for an unknown link (the passcode hash costs ~100 ms either way). A request that
  is malformed (empty or over-long token or passcode) gets the generic `400`, not `donor.invalid`.
- The token stays in the address bar and the browser history (the page needs it to reload); the web server's access
  log records the path too. Keep access logs short-lived.
- A passcode check retries at most 3 times on a counter conflict (each retry repeats the hash); under heavy contention
  a wrong guess may then go uncounted.
- Old donor sessions and links are not cleaned up yet (retention: [#25](https://github.com/VitaliyBay/DroneAid.Warehouse/issues/25)).
