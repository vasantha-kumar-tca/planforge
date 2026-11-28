# ReqMapper: AI Requirement-to-Resource Mapper

Enterprise planning assistant. It takes a plain functional requirements document, proposes a
technology stack (mandated tech first, then the team's skills), breaks the work into technical
tasks, assigns them to a multi-skilled resource pool within capacity, flags skill gaps, and can
export a PowerPoint deck. Product vision and roadmap: [docs/product/blueprint.md](docs/product/blueprint.md).

This codebase is also a **showcase**: people will read it to learn how it works. Clarity beats
cleverness, and every shortcut has to be justified in writing.

## Repository map

| Path | What lives there |
|---|---|
| `src/Agents/` | **Reusable agents library**, packable as NuGet. Knows nothing about this app. |
| `src/Agents/ReqMapper.Agents.Abstractions` | Contracts and ports (interfaces the host implements) |
| `src/Agents/ReqMapper.Agents` | Microsoft Agent Framework agents, deterministic tools, workflow, prompts |
| `src/Agents/ReqMapper.Agents.Presentation` | Optional .pptx deck add-on |
| `src/App/ReqMapper.Domain` | Entities, value objects, domain rules. No framework code. |
| `src/App/ReqMapper.Application` | Use cases, application DTOs, ports for persistence |
| `src/App/ReqMapper.Infrastructure` | EF Core + PostgreSQL, LLM provider, adapters for the agents library's ports |
| `src/App/ReqMapper.Api` | ASP.NET Core minimal API endpoints; the composition root |
| `src/web/` | Angular frontend |
| `tests/` | One test project per source project, plus `ReqMapper.ArchitectureTests` |
| `docs/` | Architecture, ADRs, UX specs (`docs/ux/`), codebase tour, product blueprint |
| `tools/agent-board/` | Developer tool to watch the Claude agent team (`agent-board.cmd`). **Not part of the application**: never reference it from app code, and do not change it during feature work unless asked. Claude's access is blocked by deny rules in `.claude/settings.json`; to work on the board, remove those three rules temporarily or run Claude from `tools/agent-board/` in a separate session. |

Dependency direction and the reasons for it: [docs/architecture.md](docs/architecture.md).
`ReqMapper.ArchitectureTests` fails the build if a layer references something it must not.

## Commands

Run from the repository root unless noted. One-time prerequisite (Docker Desktop required): run
`docker compose up -d --wait` first; the database tests need that PostgreSQL server running.

```
docker compose up -d --wait                 # start PostgreSQL (returns when healthy)
dotnet build ReqMapper.slnx                 # backend build (warnings are errors)
dotnet test --solution ReqMapper.slnx        # backend tests (Microsoft Testing Platform)
dotnet run --project src/App/ReqMapper.Api   # API on http://localhost:5080
dotnet format ReqMapper.slnx                 # apply .editorconfig style

cd src/web
npm start                                    # Angular on http://localhost:4200, proxies /api to the API
npm run lint | npm run test:ci | npm run build | npm run format
```

SDK: .NET SDK 11 builds the `net10.0` target (pinned in `global.json`). Node 24, Angular 22.

## Golden rules

1. **Follow the rules in `.claude/rules/`.** They load automatically for the files you touch.
   They are the coding standard for this repository, not suggestions.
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

The main session runs as the **`scrum-master`** agent (`"agent": "scrum-master"` in
`.claude/settings.json`). It talks to the user, refines requests into backlog items, and
**delegates every piece of work**. It has no file-editing tools, so it cannot write code, tests
or docs itself. All delivery follows the scrum-master's `feature-workflow` skill:
backlog item → plan + UX spec for UI work (gate 1: user approval) → build → test → review (+ UX
review for UI work) at feature completion → docs → sprint review (gate 2) → commit when the user
says so.

**Every skill belongs to exactly one agent.** It is preloaded into that agent (`skills:` in the
agent file). Specialist skills also declare `context: fork` + `agent: <owner>`, so even if
another agent invokes one, it runs inside its owner.

| Agent (model) | Owns | Skills |
|---|---|---|
| `scrum-master` (Opus) | user contact, backlog, orchestration, gates | refine-backlog-item, feature-workflow, sprint-review |
| `solution-architect` (Opus) | design, plans, ADRs, dependency choices; no production code | design-feature-plan, write-adr, evaluate-dependency |
| `ux-designer` (Opus) | UX specs in `docs/ux/` before UI is built; read-only UX review of built screens; no source code | design-user-flow, create-wireframe, define-design-system, ux-review |
| `backend-dev` (Sonnet) | Domain, Application, Infrastructure, Api | add-domain-model, add-persistence, add-use-case, add-api-endpoint |
| `ai-agent-engineer` (Opus) | `src/Agents/**`, prompts, tools, workflow, LLM provider | add-maf-agent, add-agent-tool, write-agent-prompt, configure-llm-provider, add-workflow-checkpoint, author-maf-skill |
| `frontend-dev` (Sonnet) | `src/web/**` | add-angular-feature, build-ui-component, add-signal-store, consume-agent-stream |
| `test-engineer` (Sonnet) | test gaps and design; changes tests only | write-backend-tests, write-frontend-tests, create-test-data-builders, test-agents-with-fake-llm |
| `code-reviewer` (Opus) | read-only quality gate | review-checklist, security-review, definition-of-done |
| `docs-sync` (Haiku) | navigation docs, mechanical only | update-codebase-tour, update-adr-index |

Specialists do not start other agents (they have no Agent tool); only the scrum-master does.
Adding a skill: create it under `.claude/skills/`, give it `context: fork` + `agent: <owner>`,
and add it to that agent's `skills:` list and this table.

## Automatic checks (hooks)

- After each edit, the file is formatted (`dotnet format whitespace` / Prettier).
- When a turn ends, if backend or frontend source changed since the last green check, the
  affected side is built, linted and tested. Failures block the turn from ending.
  Docs-only changes trigger nothing. State lives in `.claude/.state/` (git-ignored).
- Secrets (`.env`, keys, `*.local.json`) cannot be edited by Claude.

## Git

Conventional Commits (`feat:`, `fix:`, `refactor:`, `test:`, `docs:`, `chore:`), one branch per
feature (`feat/<short-name>`). Details: `.claude/rules/git.md`. Commit only when asked.
