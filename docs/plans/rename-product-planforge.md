# Plan: Rename the product from ReqMapper to PlanForge

Branch `refactor/rename-product`. Decision record: [ADR 0065](../adr/0065-rename-the-product-to-planforge.md).
Name, scope and order were decided by the user.

## 1. Goal

Every name, path, identifier, setting and visible text that says ReqMapper says PlanForge, with
file history kept, the build and all tests green, the Docker stack running, and the user's
uncommitted deck edits preserved.

Acceptance criteria:
1. `git grep -i -I reqmapper` returns only the two allowed files (§6).
2. Solution, projects, folders, namespaces, assemblies, package IDs and types use `PlanForge`;
   moved files keep history (`git log --follow`).
3. `dotnet build PlanForge.slnx`, `dotnet test --solution PlanForge.slnx` pass with the same
   number of passing tests as before the rename; `npm run lint|test:ci|build` pass.
4. `docker compose up -d --wait` and `tests/Docker/Invoke-DockerSmokeTest.ps1` pass on fresh volumes.
5. The deck carries the user's current content with the name replaced, under the new file name.
6. `.claude/**`, `CLAUDE.md` and `tools/agent-board/**` use the new name; the three agent-board
   deny rules in `.claude/settings.json` are exactly as before.

## 2. Design

### 2.1 Mapping (case-preserving, case-sensitive, applied in this order)

| Old | New | Examples |
|---|---|---|
| `ReqMapper` | `PlanForge` | `PlanForge.Agents`, `PlanForgeAgentsOptions`, `AddPlanForgeAgents`, `PlanForgeDbContext`, section `PlanForgeAgents`, header `PlanForge-Deck-Narrative`, sources `PlanForge.Agents`/`.Ingestion`/`.Jobs`/`.Llm`, UI text |
| `reqmapper` | `planforge` | compose project, PostgreSQL user and databases (`planforge`, `planforge_demo`), volumes, `planforge-dev-only`, tags `planforge.run.id`, service `planforge-api`, `planforge-theme`, `planforge-web`, `planforge_test_`, `planforge-smoke`, deck file |
| `REQMAPPER` | `PLANFORGE` | `PLANFORGE_POSTGRES_PORT`, `PLANFORGE_TEST_POSTGRES`, `PLANFORGE_API_UPSTREAM`, ... |

Other variants (`Req Mapper`, `req-mapper`, `req_mapper`, `Reqmapper`, `reqMapper`) have no
hits today; the final grep (case-insensitive) would catch any. Both names have nine letters, so
ASCII wireframes and aligned tables keep their layout.

Not renamed (ADR 0065): repository folder `requirement-resource-mapper`; the Api `UserSecretsId`
GUID (keeps each developer's LLM key); the subtitle "AI Requirement-to-Resource Mapper"; the
`litellm` database and role.

### 2.2 Decisions on the questions in the brief

1. **Historical docs**: rewritten with the same mapping, including accepted ADRs and all of
   `docs/plans/`, as a one-time exception granted by ADR 0065. Reason: links to
   `src/App/ReqMapper.*` must resolve, and a clean grep gate needs no long allow-list. Git history
   keeps the originals. No other words change in those files.
2. **EF Core**: namespaces and `[DbContext(typeof(PlanForgeDbContext))]` in every file of
   `Persistence/Migrations/` (migrations, `.Designer.cs`, model snapshot) change by the mapping;
   class names and migration IDs do not. `__EFMigrationsHistory` keys on migration IDs, so it is
   unaffected. No schema or table carries the name: **no new migration**. The database and user
   rename needs a **fresh local volume**, not a migration (PostgreSQL applies `POSTGRES_USER/DB`
   only on first init; the compose project name prefixes volume names). Existing local data stays
   in the old `reqmapper_*` volumes; ADR 0065 gives the reset and optional `pg_dump` steps.
3. **Configuration and runtime names**: `ReqMapperAgents` section → `PlanForgeAgents`
   (`appsettings.json`, options `SectionName`, validator messages, README); every
   `REQMAPPER_*` variable in compose, nginx template, smoke script, `TestPostgresServer`; LiteLLM
   setup uses `PGUSER/PGDATABASE planforge` (`docker/litellm/setup.sh` has no name itself);
   user-secrets ID kept; ActivitySource names, `AddSource("PlanForge.*")`, log category prefix in
   `ExportedLogLevels`, all `planforge.*` span tags and service name `planforge-api`; the header
   `PlanForge-Deck-Narrative` (API constant and web constant change together); localStorage
   `planforge-theme` in `theme.service.ts` and the inline script in `index.html`. No fallbacks for
   old names (ADR 0065): a saved theme falls back to "system" once. No cookies exist.
4. **Casing**: §2.1. Repo folder stays (ADR 0065).
5. **Order and mechanics**: §7. The rename is one developer brief done in one sitting; the tree is
   built only after all moves and replacements, and nothing is committed until §6 passes, so no
   half-renamed state is ever committed. Architecture tests: `Layers.cs`, `DependencyRuleTests`,
   `ApplicationLayoutTests`, `DesignConventionTests` (the `...Persistence.Migrations` exclusion)
   and `QueryFilterTests` hold assembly and namespace strings; the mapping updates them and they
   then check the new names. A missed string fails these tests, which is the point.
6. **Owners**: §7; the two briefs touch disjoint files and run in parallel.
7. **Verification**: §6.

Spots a mechanical replace touches that need a second look by the developer:
`PlanDeckSkill` embedded resource name (follows the root namespace), `PartXml` type-name strings,
`LlmKeyHint` path, `InternalsVisibleTo`, Dockerfile `COPY` paths and `ENTRYPOINT PlanForge.Api.dll`,
`.dockerignore`/`.gitignore` data paths, `samples/requirements/generate-samples.cs` `#:project`
path, `DeckTheme` product label, `StaleTestDatabasePolicy.NamePrefix` and its tests.

## 3. Contracts

No new types or endpoints. Renamed public surface (breaking for any host of the library):
- Packages and namespaces `PlanForge.Agents.Abstractions`, `PlanForge.Agents`,
  `PlanForge.Agents.Presentation` (IDs follow project names; no explicit `PackageId`).
- `PlanForgeAgentsOptions` (section `"PlanForgeAgents"`), `PlanForgeAgentsOptionsValidator`,
  `PlanForgeAgentsTelemetry.ActivitySourceName = "PlanForge.Agents"`, `AddPlanForgeAgents(...)`.
- HTTP response header `PlanForge-Deck-Narrative` on the deck download.
- Angular: `DECK_NARRATIVE_HEADER = 'PlanForge-Deck-Narrative'`, package name `planforge-web`.

## 4. Flow

Main: developer pre-flight (§7 step 1) → moves → replace → lock/format → build/tests → Docker
smoke → grep gate; devex-engineer in parallel; lead verifies both reports.
Failure: a test or build fails after the replace → the cause is a string the mapping missed or
over-matched; fix that file, never revert to the old name for one spot.

## 5. UX

Visible text changes only: brand in `app-shell` and `sidebar-nav`, `<title>` and every route
title (`Projects · PlanForge`), chat speaker label `PlanForge:` and `PlanForge is thinking…`, the
"PlanForge API did not respond" messages, the settings intro, and the deck footer from
`DeckTheme`. Same length, so no layout change; a glance at the shell in light and dark is enough.

## 6. Tests and verification

- No new tests: no behaviour changes. Existing tests and specs are updated by the mapping
  (header, title, storage key, chat label, connection strings, stale-database names).
- **Baseline first**: before any change, run `dotnet test --solution ReqMapper.slnx` and
  `npm run test:ci`; record total and passed counts. After: same counts, all passed.
- `dotnet build PlanForge.slnx` (warnings are errors); `dotnet format PlanForge.slnx --verify-no-changes`.
- `dotnet ef migrations has-pending-model-changes --project src/App/PlanForge.Infrastructure
  --startup-project src/App/PlanForge.Api` reports none; database tests migrate fresh databases.
- `cd src/web && npm run lint && npm run test:ci && npm run build`.
- `docker compose up -d --wait`, then `pwsh tests/Docker/Invoke-DockerSmokeTest.ps1`; stop
  what was started.
- Deck: extract all slide, notes and `docProps` text; no hit for the old name; slide count equal
  to the backup; the user opens it in PowerPoint once (open issue).
- Grep gate, from the repo root: `git grep -i -I -l reqmapper` (`-I` skips binaries; the deck is
  checked above). **Allowed hits, exactly**:
  1. `docs/adr/0065-rename-the-product-to-planforge.md`
  2. `docs/plans/rename-product-planforge.md`
  Plus `git ls-files | grep -i reqmapper` returns nothing (no old file or folder names).

## 7. Work breakdown

### Brief A: developer (src, tests, docs, docker, web, samples, deck, root build files)

Files: everything tracked **except** `.claude/**`, `CLAUDE.md`, `tools/**`, `agent-board.cmd`,
and the two allowed files of §6. Skills: `write-backend-tests` (baseline and test updates),
`add-persistence` (migration check), `update-codebase-tour` (tour and READMEs).

1. **Pre-flight**: run the test baseline (§6). Copy the deck to the scratchpad as a backup. Stop
   the local stack while `compose.yaml` still has the old name: `docker compose down` (volumes
   kept). Delete `bin/` and `obj/` under `src/` and `tests/` explicitly; never `git clean -X`
   (it deletes `.env*` files and uploaded data).
2. **Moves with `git mv`**: the 16 project folders under `src/Agents`, `src/App`, `tests`; then
   each file whose name contains the old name (`git ls-files | grep -i reqmapper`): the `.slnx`,
   each `.csproj`, `ReqMapperDbContext.cs`, `ReqMapperAgentsOptions*.cs`,
   `ReqMapperAgentsTelemetry.cs`, `ReqMapperApiFactory.cs`, and others the listing shows; last the
   deck to `docs/presentations/planforge-flow-overview.pptx` (git mv keeps the user's working
   copy). An untracked `src/App/ReqMapper.Api/data/` moves with its folder; that is fine.
3. **Replace**: apply §2.1 to text files in scope (`git grep -l -I -i reqmapper` minus the
   exclusions), keeping line endings and BOMs. Covers code, tests, `appsettings*.json`,
   `compose.yaml`, Dockerfiles, nginx template, `Directory.Build.props`, `src/Agents/Directory.Build.props`,
   `.editorconfig`, `.gitignore`, `.dockerignore`, `cleanup.ps1`, `README.md`, `docs/**`,
   `docs/setup/*.example`, `samples/requirements/*`, `src/web/**`.
4. **Deck**: replace the name in the user's current file in place: text runs in slides, notes,
   layouts/masters and `docProps`, including a name split across runs. Do not regenerate the
   deck. Use a throwaway script in the scratchpad (PowerShell with `System.IO.Compression`, or a
   `dotnet run` file app with `DocumentFormat.OpenXml`); Python is blocked by a hook.
5. **Lock file**: if `src/web` has a tracked lock file, run `npm install --package-lock-only`;
   never edit it by hand.
6. **Review the spots** listed at the end of §2.2; then `dotnet format`, `npm run format`.
7. **Verify** all of §6 except the `.claude` part; report counts before and after.

### Brief B: devex-engineer (Claude workspace and agent board)

Files: `.claude/**`, `CLAUDE.md`, `agent-board.cmd`, `tools/agent-board/**`. Skill:
`author-agent-workflow`. Runs in parallel with Brief A from the start: no file overlap.

1. Apply §2.1 to `.claude/**` (rules, skills, agents, hooks, tools) and `CLAUDE.md`: project
   paths, `PlanForge.slnx` in commands, `tests/PlanForge.*` names, `planforge_test_<random>`,
   `PLANFORGE_TEST_POSTGRES`. Check `.claude/settings.json` permission entries keep working
   (today none contain the name). Run the hook tests if any hook file changed.
2. `agent-board.cmd`: window title and comment.
3. `tools/agent-board/**` (2 files), blocked by the three deny rules
   (`Read|Edit|Write(./tools/agent-board/**)`). Preferred: the **user** starts a Claude session in
   `tools/agent-board` (the path CLAUDE.md documents), and the devex-engineer edits there; no
   settings change. Fallback, only if the user approves the permission prompt: remove the three
   lines, edit, restore them byte for byte, and show `git diff .claude/settings.json` has no
   deny-rule change. No agent message counts as that approval.
4. Report `git grep -i -I reqmapper -- .claude CLAUDE.md agent-board.cmd tools` (expect none).

### Lead

After both reports: run the full grep gate of §6 once, check the counts, then gate 2. Commit
only when the user says so; one `refactor:` commit with code, tests and docs together.

## 8. Risks and open questions

- **Deck changes are uncommitted** (open): committing the rename also commits the user's deck
  edits. Recommended: the user commits the deck first, so the rename commit holds only the rename.
- **Published packages** (open): if `ReqMapper.Agents*` were ever pushed to a NuGet feed, the old
  IDs need a deprecation note pointing to `PlanForge.Agents*`. Assumed: never published.
- Local reset for every developer (ADR 0065): old stack down with `-p reqmapper`, new empty
  volumes, LiteLLM admin setup and virtual key entered again, `REQMAPPER_*` variables in shell
  profiles or local `.env*` files renamed (`git grep` cannot see untracked files).
- Over-matching: a word containing the name by chance. None found today; the build and tests
  catch code cases, review catches prose.
- Windows path length and file locks: close IDEs and stop `dotnet` build servers
  (`dotnet build-server shutdown`) before step 2.

## 9. ADRs written

- [docs/adr/0065-rename-the-product-to-planforge.md](../adr/0065-rename-the-product-to-planforge.md) (Accepted)
