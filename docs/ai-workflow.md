# Working on DroneAid Warehouse with AI (Claude Code)

This repo is set up so an AI assistant can implement features with consistent architecture and verified quality.
Everything below lives in the repo, so any session (desktop app, CLI, web) gets the same context.

## What's in place

| Piece | Where | Purpose |
|---|---|---|
| Project memory | `CLAUDE.md` | Rules, commands, doc map, definition of done — loaded automatically every session |
| Product & architecture docs | `docs/` | The "what" and the "how"; skills point the AI at the right file |
| Skills (slash commands) | `.claude/skills/` | Repeatable recipes for this codebase |
| Subagents | `.claude/agents/` | Focused reviewers / test writer |
| Permissions | `.claude/settings.json` | Pre-approved safe commands (build, test); `.env` reads denied |
| Guard rails in code | analyzers, Angular compiler, integration and e2e tests | Mistakes fail the build instead of relying on review |
| CI | `.github/workflows/ci.yml` | The same gate on every push / PR |
| Optional hook | `.githooks/pre-commit` | Runs tests / build for staged code changes |

## Skills

| Command | When |
|---|---|
| `/product-discovery` | An unclear idea: ask the right questions and write `docs/features/` spec before any code |
| `/implement-feature #N` | Default for approved work: issue → plan → tests → code → `/verify` → docs |
| `/verify` | Full quality gate before calling something done |
| `/verify-local-stack` | Start and check the Docker stack (web, API, PostgreSQL) without destroying data |
| `/review-change` | Review a change for defects, security, responsive UX, tests, docs |
| `/adr <title>` | Record a decision |

Built-in commands that complement them: `/code-review`, `/security-review`, `/simplify`, `/run`.

## Agents

- **product-reviewer**: brainstorms an idea or reviews a spec from the user's side: options, edge cases, smallest scope.
  Use it before `/product-discovery` writes the spec.
- **architecture-reviewer**: API/web/database boundaries, workflow and authorization rules, migrations, ADR need.
- **test-engineer**: writes missing tests; reproduces bugs with failing tests.
- **frontend-reviewer**: design tokens, a11y, responsive layouts at four widths, translations.

Ask for them by name ("use the architecture-reviewer agent on this branch").

## Tracking work

GitHub is the source of truth for status:

- **Issues**: one per roadmap item, with acceptance criteria and "Depends on" links.
- **Milestones**: one per stage; the milestone page shows % done.
- **Labels**: `area: …`, `decision needed`.
- **PRs**: `Closes #N` in the body; merging closes the issue.
- [roadmap.md](roadmap.md) is the plan with links, not status. [open-questions.md](open-questions.md) holds decisions
  still to make; an answered question becomes an ADR in [decisions/](decisions/).
- The former [TODO.md](TODO.md) items were migrated to issues; add new work as an issue, not to `TODO.md`.

## Recommended loop for one issue

1. `git checkout main; git pull`
2. `/implement-feature #N`: it creates `feat/N-…`, reads the issue and spec, plans. For multi-area work ask for plan
   mode first and review the plan.
3. Let it run tests-first; answer the product questions it raises.
4. `/verify` must end with **ready**; for Docker or integration changes also `/verify-local-stack`.
5. Ask the `architecture-reviewer` (and `frontend-reviewer` for UI); then `/code-review`.
6. Commit (concise, imperative message), push, open a PR; CI must be green.
7. Merge: the issue closes and the milestone progress updates.

## Optional pre-commit hook

The repository provides `.githooks/pre-commit`. For staged API or test changes it runs `dotnet test`; for staged Angular
changes it runs `npm run build`. It does not run for documentation-only commits. Enable it once per clone:

```powershell
.\scripts\enable-git-hooks.ps1
```

If a required runtime is unavailable, fix the local environment and rerun the commit rather than bypassing the hook.

## Keeping the AI context healthy

- When a rule is broken twice, add it to `CLAUDE.md` (short, imperative) or turn it into a test/analyzer rule.
- Keep the docs and the issues current; skills rely on them.
- Decisions go into ADRs, not chat history.
- Keep `CLAUDE.md` concise; put details in `docs/` and link them.
