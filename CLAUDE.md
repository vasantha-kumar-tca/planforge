# ReqMapper: AI Requirement-to-Resource Mapper

Enterprise planning assistant. It takes a plain functional requirements document, proposes a
technology stack (mandated tech first, then the team's skills), breaks the work into technical
tasks, assigns them to a multi-skilled resource pool within capacity, flags skill gaps, and can
export a PowerPoint deck. Product vision and roadmap: [docs/product/blueprint.md](docs/product/blueprint.md).

This codebase is also a **showcase**: clarity beats cleverness; justify every shortcut in writing.

## Repository map

| Path | What lives there |
|---|---|
| `src/Agents/` | **Reusable agents library**, packable as NuGet. Knows nothing about this app. |
| `src/Agents/ReqMapper.Agents.Abstractions` | Contracts and ports (interfaces the host implements) |
| `src/Agents/ReqMapper.Agents` | Microsoft Agent Framework agents, deterministic tools, workflow, prompts |
| `src/Agents/ReqMapper.Agents.Presentation` | Optional .pptx deck add-on |
| `src/App/ReqMapper.Domain` | Entities, value objects, domain rules. No framework code. |
| `src/App/ReqMapper.Application` | Use cases, application DTOs, ports for persistence |
| `src/App/ReqMapper.Application.Contracts` | Ports and boundary records that Infrastructure implements and Application consumes; no packages |
| `src/App/ReqMapper.Infrastructure` | EF Core + PostgreSQL, LLM provider, adapters for the agents library's ports |
| `src/App/ReqMapper.Api` | ASP.NET Core minimal API endpoints; the composition root |
| `src/web/` | Angular frontend |
| `compose.yaml`, `docker/` | Compose stack and container helper scripts (`docker/litellm/setup.sh`) |
| `samples/` | Synthetic demo requirements documents (PDFs) for trying the planning workflow; the app does not load them |
| `tests/` | One test project per source project, plus `ReqMapper.ArchitectureTests`, `tests/Docker/` smoke script |
| `docs/` | Architecture, ADRs, UX specs (`docs/ux/`), codebase tour, product blueprint |
| `tools/agent-board/` | Developer tool to watch the agent team. **Not part of the application**: never reference it from app code or change it unless asked. Three deny rules in `.claude/settings.json` block Claude; remove them or run Claude from that folder to work on it. |

Dependency direction: [docs/architecture.md](docs/architecture.md); `ReqMapper.ArchitectureTests` fails the build on violations.

## Commands

Run from the repository root unless noted. One-time prerequisite (Docker Desktop required): run
`docker compose up -d --wait` first; the database tests need that PostgreSQL server running.

```
docker compose up -d --wait                 # start PostgreSQL
dotnet build ReqMapper.slnx                 # backend build (warnings are errors)
dotnet test --solution ReqMapper.slnx        # backend tests
dotnet run --project src/App/ReqMapper.Api   # API on :5080
dotnet format ReqMapper.slnx                 # apply .editorconfig style
pwsh ./cleanup.ps1                           # PowerShell: format + safe fixes, verify, build

cd src/web
npm start                                    # Angular on :4200, proxies /api
npm run lint | npm run test:ci | npm run build | npm run format
```

SDK: .NET SDK 11 builds the `net10.0` target (pinned in `global.json`). Node 24, Angular 22.

## Golden rules

1. **Follow `.claude/rules/`.** They load for the files you touch and are the coding standard.
2. **Fix the cause, never the symptom.** Do not suppress warnings, add `#pragma`,
   `eslint-disable`, `!` null-forgiving, `any`, or skip tests to get green. If a rule is wrong,
   change it in `.editorconfig` / `eslint.config.js` with an ADR, and say so.
3. **The LLM proposes; C# decides and verifies.** Anything that must be correct (hours,
   capacity, matching, assignments) is deterministic C# code with unit tests; agents may call
   some of it as tools.
4. **The agents library stays independent.** Nothing in `src/Agents/` may reference `src/App/`,
   EF Core or ASP.NET Core.
5. **Every change ships with tests** (not test-first, but never "tests later").
6. **Write it down.** A significant decision gets an ADR in `docs/adr/`. A new feature updates
   `docs/codebase-tour.md` if it adds a place a newcomer should look.
7. **Ask instead of guessing** when a requirement is ambiguous or a decision belongs to the user.

## How work is done here: a scrum team of agents

The main session runs as `scrum-master` (`"agent"` in `.claude/settings.json`): it delegates all work,
no file-editing tools. Flow (`feature-workflow`): backlog item → plan + UX spec for UI
(gate 1: user approval) → build → test → review (+ UX review) → docs → sprint review (gate 2) →
commit when the user says so. Only the scrum-master starts agents. Each skill has one owner.

| Agent (model) | Owns | Skills |
|---|---|---|
| `scrum-master` (Opus) | user contact, backlog, gates | refine-backlog-item, feature-workflow, sprint-review |
| `solution-architect` (Opus) | design, plans, ADRs | design-feature-plan, write-adr, evaluate-dependency |
| `ux-designer` (Opus; Sonnet for `UX re-check:`) | UX specs in `docs/ux/`; read-only UX review | design-user-flow, create-wireframe, define-design-system, ux-review, craft-visual-design |
| `backend-dev` (Sonnet) | Domain, Application, Infrastructure, Api, `compose.yaml`, `docker/**` | add-domain-model, add-persistence, add-use-case, add-api-endpoint |
| `ai-agent-engineer` (Sonnet) | `src/Agents/**`, prompts, tools, workflow, LLM provider | add-maf-agent, add-agent-tool, write-agent-prompt, configure-llm-provider, add-workflow-checkpoint, author-maf-skill |
| `frontend-dev` (Sonnet) | `src/web/**` | add-angular-feature, build-ui-component, add-signal-store, consume-agent-stream |
| `test-engineer` (Sonnet) | tests | write-backend-tests, write-frontend-tests, create-test-data-builders, test-agents-with-fake-llm |
| `code-reviewer` (Opus; Sonnet for `Re-check:`) | read-only review | review-checklist, security-review, definition-of-done |
| `docs-sync` (Haiku) | navigation docs | update-codebase-tour, update-adr-index |
| `devex-engineer` (Sonnet) | `.claude/**`, Claude-workflow parts of CLAUDE.md | build-hook, author-agent-workflow, trim-context |

Ask for Opus per call for hard workflow or checkpoint design. New skill: `.claude/skills/<name>/` with `context: fork` + `agent: <owner>`; add it
to the owner's `skills:` and this table.

## Automatic checks (hooks)

- After each edit the file is formatted (`dotnet format whitespace`, Prettier).
- Secrets (`.env`, keys, `*.local.json`) cannot be edited by Claude.
- The ux-designer's Bash is limited by a hook to the one preview screenshot command.
- No automatic turn-end checks: dev and test agents run build, lint and tests themselves and report
  them under `Checks:`; the scrum-master verifies those reports before review.

## Reporting

Subagents reply in at most 250 words (400 for `Review:`, `UX review:`), no filler:
`Outcome: DONE|BLOCKED|APPROVE|CHANGES - <line>`, then `Files:`, `Checks:`, `Open issues:`. The
scrum-master sends a report in another format back once.

## Compact instructions

Keep: branch, backlog item, acceptance criteria, plan path and step, gate status, open findings.
Drop tool output, file contents.

## Git

Conventional Commits, one branch per feature (`feat/<short-name>`): `.claude/rules/git.md`. Commit only
when asked.
