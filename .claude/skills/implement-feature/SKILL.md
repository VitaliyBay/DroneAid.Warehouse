---
name: implement-feature
description: Implement one DroneAid Warehouse GitHub issue or documented feature end to end — read the spec, plan, write tests first, implement, run the quality gate, update docs. Use whenever the user asks to build, add or implement functionality or a behavior change in this repo.
argument-hint: "#<issue number> | <feature description>"
---

# Implement a feature

Feature: $ARGUMENTS

Not for a documentation-only proposal or an unscoped idea: use `/product-discovery` first in those cases.

## 1. Understand (no code yet)

1. **Get the issue.** If given `#N`, run `gh issue view N --json title,body,labels,milestone,state`; its acceptance
   criteria are the scope. If given a description, find the matching issue (`gh issue list --search "<words>"`); if none
   exists, say so and offer to create one from the Feature template, or find the item in `docs/TODO.md`. Check that
   "Depends on" issues are closed. The label `decision needed` means check `docs/open-questions.md` first.
2. Read `CLAUDE.md`, the matching `docs/features/` spec and `docs/architecture/README.md`. If no spec exists, create one
   and add it to `docs/README.md` before implementation.
3. List ambiguities. Decide small ones with a sensible default and state it; ask the user only for real product
   decisions.

## 2. Plan

Branch from up-to-date `main`: `feat/<N>-<short-name>` (or `fix/…`). Write a short plan: API endpoints (method, route,
DTOs, error codes), entities/migration, Angular views and translations, tests. Keep it to one item; split bigger work.
Use plan mode for anything that changes the database schema or more than one area.

## 3. Tests first

- Endpoints and rules → API integration tests; logic → xUnit unit tests.
- Frontend logic → Angular unit tests; visible flows → Playwright tests in `e2e/`.
- Bug fix → reproduce with a failing test first.

## 4. Implement

Smallest complete slice that meets the documented behavior. API rules stay in ASP.NET Core; database access stays out of
Angular; use the `/api` route, never a hard-coded host. Follow `docs/conventions.md`. For user-facing work verify phone,
tablet, laptop and desktop widths, keyboard-accessible controls, understandable errors and all four languages.

## 5. Verify

Run `/verify` (and `/verify-local-stack` or `./scripts/run-e2e.ps1` when the stack or integration changed and Docker is
available). Fix everything; don't suppress analyzers or skip tests to get green.

## 6. Review and document

- Ask the `architecture-reviewer` agent to review if the API contract, schema, Docker or auth changed; the
  `frontend-reviewer` agent for UI changes.
- Update the feature spec in `docs/features/`, `docs/architecture/` for design changes, an ADR (`/adr`) for decisions,
  and keep `docs/TODO.md` current until its items live in issues.
- Go through the acceptance criteria one by one and state which are met; anything not met is done now or reported.
- Make focused commits per reviewable slice (concise, imperative messages). Summarize: what changed, tests added,
  validation that could not be run, follow-ups. The PR body contains `Closes #N`.
