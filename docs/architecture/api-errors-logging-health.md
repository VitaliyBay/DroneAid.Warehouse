# API errors, logging and health

Decided for [#19](https://github.com/VitaliyBay/DroneAid.Warehouse/issues/19). The API owns these rules; the web app only
translates and displays.

## One error shape

Every error response, whatever its cause, is:

```json
{ "code": "drone.code.duplicate", "message": "A drone with the code X already exists.", "args": { "code": "X" } }
```

`code` is stable and is what the web app translates (`error.<code>` in the four language files); `message` is an English
fallback; `args` fills the placeholders of the translation. The shared type is `ApiError` (`Contracts/ApiError.cs`).

| Status | Code | When |
|---|---|---|
| 400 | feature codes (`drone.code.required` …) | A rule of the feature was broken (set by the controller) |
| 400 | `request.invalid` | The request could not be read: bad JSON, unknown enum value, missing `[Required]` field. `args.fields` names the fields (as the client sends them) |
| 401 / 404 | `auth.invalid`, `drone.notFound` … | As before |
| 409 | `drone.code.duplicate` | The code is taken, including when two requests race and the unique index decides |
| 409 | `request.conflict` | Any other unique-index violation that no controller handled |
| 400 / 413 / 408 | `request.invalid` | Kestrel refused the request (body too large, cut off, malformed): its status is kept, logged at Information |
| 500 | `server.error` | Anything unexpected. `args.traceId` links the response to the log entry |

Rules:
- The global handler (`Infrastructure/ApiExceptionHandler`, an `IExceptionHandler`) is the **only** place that catches
  unexpected exceptions. It logs the exception with the trace id and answers with a generic message: **nothing from the
  exception (message, stack, connection string) is sent to the client.** Controllers catch only what they can answer
  precisely, e.g. `DbUpdateException` for a unique violation.
- A request cancelled by the client (`OperationCanceledException` while the request is aborted) is answered with 499
  and is not logged as an error.
- Tests assert the `code`, never the English message.
- The inventory endpoints still return `{ message }` only; moving them to `ApiError` belongs with their screens.
- Responses the framework itself produces (an unknown route, 405, a future 401/403) have an empty body. The web app
  falls back to its own text for those. Add `UseStatusCodePages` with the same shape when authentication (#18) arrives.

## Logging

- Console logging through `ILogger<T>`. In `Development` the readable default format; in any other environment one JSON
  object per line with scopes, so the trace id (`TraceId`, `SpanId`) is on every entry and a log tool can filter on it.
- Message templates with named placeholders (`"Drone {DroneId} updated"`), never string interpolation.
- Levels: `Information` for something that happened (a drone created or changed), `Warning` for an expected problem
  (a failed sign-in, a refused unique value), `Error` for an exception (the global handler).
- Never log passwords, tokens or personal data. A failed sign-in logs no user name (people mistype the password into
  that field); a successful one logs the user id.
- A 500 response and its log entry share the `traceId`; start a support investigation from it.
- Failed sign-ins carry no user name and no IP address (an IP is personal data). To see who is hammering the login, use
  the reverse proxy's access log (Caddy / Traefik), which has the address and the time.

## Health checks

| Endpoint | Checks | Use |
|---|---|---|
| `GET /health/live` | Nothing: the process answers | The Docker healthcheck in `docker-compose.prod.yml` and restart decisions. It must not depend on the database, or a database outage would make an orchestrator restart a healthy API |
| `GET /health/ready` | The database accepts a connection | Monitoring and alerts: "can this instance serve requests?" |
| `GET /health` | Same as ready | Kept for older monitors; do not use it as a liveness probe |

The web server (Caddy) answers `/health*` with 404, so the endpoints are reachable only inside the Docker network (the
Docker healthcheck and `docker exec`). Without that rule the single-page fallback would return the app's `index.html`
with 200 and a monitor would always see "healthy". Exposing a health URL to an external uptime monitor is a deliberate
decision for the monitoring work (#33).

Responses are `{ "status": "healthy" | "unhealthy" }` (readiness adds `"checks": { "database": "…" }`) with 200 or 503, and
never contain connection details; the cause is in the log.
