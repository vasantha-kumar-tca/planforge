# 0065. Rename the product to PlanForge

- **Status**: Accepted
- **Date**: 2026-12-16
- **Extends**: [ADR 0019](0019-postgresql-on-localhost-for-the-app-database.md),
  [ADR 0020](0020-ef-core-migrations-are-generated-code.md),
  [ADR 0027](0027-run-the-whole-app-from-docker-compose-for-demos.md) (not superseded)

## Context

The user renamed the product from **ReqMapper** to **PlanForge**. The old name is everywhere:
the solution, 16 project folders and assemblies, every namespace, the NuGet package IDs of the
packable `src/Agents/` library, type names (`ReqMapperAgentsOptions`, `ReqMapperDbContext`), the
`ReqMapperAgents` configuration section, `REQMAPPER_*` environment variables, the compose project,
the PostgreSQL user, databases and volumes, OpenTelemetry source and tag names, one HTTP header
(`ReqMapper-Deck-Narrative`), one browser storage key, the UI text, the docs and the Claude
workspace. The plan is [rename-product-planforge.md](../plans/rename-product-planforge.md).

Two existing rules pull against a full rename: accepted ADRs are never edited
([documentation rule](../../.claude/rules/documentation.md)), and EF Core migration files are
generated code that must not be hand-edited (ADR 0020). A half-renamed codebase is worse for a
showcase than either: links to `src/App/ReqMapper.*` break, and a newcomer sees two names.

## Decision

We rename every occurrence, in one change on one branch, with a case-preserving mapping:
`ReqMapper` → `PlanForge`, `reqmapper` → `planforge`, `REQMAPPER` → `PLANFORGE`. Both names have
nine letters, so text alignment in ASCII wireframes and tables does not move.

- **Files and folders** move with `git mv`, so `git log --follow` keeps their history.
- **Historical docs are rewritten too.** As a one-time exception to the "accepted ADRs are not
  edited" rule, this ADR allows the mechanical name replacement in every ADR and every plan under
  `docs/plans/`. No other word changes. Git history keeps the original text. Only this ADR and the
  rename plan keep the old name, because they describe the rename.
- **Migrations**: the replacement in `Persistence/Migrations/` changes only namespaces and the
  `DbContext` type name. EF Core would generate the same text from the renamed `DbContext`, so
  this is not a hand edit in the sense of ADR 0020. `__EFMigrationsHistory` stores migration IDs
  (`20261127120500_InitialResourcePool`), which do not change. No new migration is needed: no
  table, column or schema carries the name.
- **Local databases start fresh.** The PostgreSQL user and database names are set only when a
  volume is first created, and the compose project name becomes part of every volume name. The
  new stack therefore gets new, empty volumes (`planforge_planforge-postgres-data`,
  `planforge_planforge-api-data`); the sample team is seeded again. Old volumes are left in place
  for the developer to delete.
- **Kept on purpose**: the repository folder `requirement-resource-mapper` (it describes the
  domain, not the brand, and renaming it would break every local clone path), the user-secrets ID
  in the Api project (a GUID, not a name; keeping it keeps each developer's stored LLM key), and
  the product subtitle "AI Requirement-to-Resource Mapper".
- **No compatibility shims**: no fallback for the old configuration section, environment
  variables, header or `reqmapper-theme` storage key. The app has no deployed users; a shim would
  be permanent code for a one-time move.

## Alternatives considered

- **Rename code, leave ADRs and old plans as history with a note**: 34 ADRs and many plans would
  keep links to folders that no longer exist (the documentation rule requires every relative link
  to resolve), and the final `git grep` check would need hundreds of allowed hits, which hides real
  misses. Rejected.
- **Rename only visible text (UI, README, deck), keep code names**: smallest change, but the
  showcase would teach two names for one thing, and the published library IDs would keep the old
  brand. Rejected by the user's scope.
- **Keep the old volumes by pinning `name:` on each compose volume**: existing data survives, but
  the old name stays in `compose.yaml` for good, and the PostgreSQL user inside would still be
  `reqmapper`. Rejected; the optional dump below covers anyone who needs their data.

## Consequences

- Positive: one name everywhere; `git grep -i reqmapper` becomes a simple, complete check.
- Negative: every developer must do a one-time local reset (below). LiteLLM's admin settings
  (provider keys, models, the virtual key) live in the old volume, so they are entered again and
  the new virtual key goes into `.env.llm`. Old `reqmapper_test_*` databases are no longer swept;
  they disappear with the old volume. Anyone who set `REQMAPPER_*` or `ReqMapperAgents__*`
  variables in a shell profile or a local `.env*` file must rename them.
- One-time local reset, run **before** pulling the renamed `compose.yaml` (afterwards, use
  `-p reqmapper`): `docker compose -p reqmapper down`. Optional, to keep data:
  `docker compose -p reqmapper exec -T postgres pg_dump -U reqmapper -Fc <db> > <db>.dump` for `reqmapper`,
  `reqmapper_demo` and `litellm`, then `pg_restore --no-owner` into the new server. When done:
  `docker volume rm reqmapper_reqmapper-postgres-data reqmapper_reqmapper-api-data`.
- Enforcement: the final verification step of the plan (`git grep -i reqmapper` returns only
  this ADR and the plan), the unchanged count of passing tests, `ReqMapper.ArchitectureTests`
  renamed to `PlanForge.ArchitectureTests` checking the new assembly names, and the Docker smoke
  script.
