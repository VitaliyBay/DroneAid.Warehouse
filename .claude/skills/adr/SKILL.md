---
name: adr
description: Record an architecture decision (ADR) in docs/decisions — hosting, a new library or framework, a change to the architecture or API contract, or the resolution of an open question. Use when such a decision is made or proposed.
argument-hint: "<decision title>"
---

# Write an ADR

Decision: $ARGUMENTS

1. Next number = highest in `docs/decisions/` + 1, four digits. File: `NNNN-kebab-title.md` from
   `docs/decisions/0000-template.md`.
2. Fill Context (forces, options considered with one-line pros/cons), Decision (concrete), Consequences (what changes
   now: code, tests, docs). Keep it under one page. Status `Proposed` unless the user confirmed → `Accepted`.
3. Add the row to the table in `docs/decisions/README.md`.
4. If it resolves an open question, move it to "Decided" in `docs/open-questions.md` with a link.
5. If it supersedes an ADR, set the old one's status to `Superseded by NNNN` (don't rewrite its content).
6. Apply consequences in the same change where practical (update `docs/architecture/`, `CLAUDE.md` rules).
