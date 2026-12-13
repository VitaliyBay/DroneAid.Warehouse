---
name: verify
description: Run DroneAid Warehouse's full local quality gate (restore, build, format check, .NET unit and integration tests, Angular build and unit tests) and report results. Use before saying work is done, before committing, or when asked to check/verify the code.
---

# Quality gate

Run from the repo root and report each step as pass/fail with the relevant error output. Read errors; don't guess.

```powershell
dotnet build DroneAid.Barcelona.sln --nologo
dotnet format DroneAid.Barcelona.sln --verify-no-changes
dotnet test DroneAid.Barcelona.sln --nologo
cd src/droneaid-barcelona-web; npm run build; npm test -- --watch=false --browsers=ChromeHeadless; cd ../..
```

Notes:
- `./scripts/run-e2e.ps1` (browser e2e, Docker required) is part of the gate when a visible flow, the API contract,
  Docker or migrations changed. If Docker is down, say so explicitly; don't report the suite as passing.
- Format failure: run `dotnet format DroneAid.Barcelona.sln`, then re-run the check.
- If `npm run build` fails because `node_modules` is missing, run `npm ci` first.
- Never "fix" a failure by deleting or skipping tests, suppressing analyzers, or loosening compiler settings. If a rule
  seems wrong, explain and ask.

Finish with a one-line verdict: **ready** or **not ready** (and what's left).
