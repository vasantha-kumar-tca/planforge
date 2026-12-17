# AI-Assisted Development Workflow

PlanForge is built with an explicit **Claude Code** multi-agent workflow designed to prevent architectural drift and shortcut accumulation. Rather than relying solely on prompt instructions, the workspace enforces rules mechanically through compiler settings, architecture tests, ESLint, and deterministic Node hooks.

For the concise runtime summary, see [CLAUDE.md](../CLAUDE.md) and the architectural decisions in [ADR 0007](adr/0007-claude-code-workspace.md) and [ADR 0041](adr/0041-lean-agent-team-and-on-demand-skills.md).

## End-to-End Delivery Flow

```mermaid
flowchart TD
    User(["User Request"]) --> Lead["lead (Sonnet)<br/>Main session · single point of contact<br/>Skills: refine-backlog-item, feature-workflow, sprint-review"]

    Lead --> Size{"Size the work<br/>(feature-workflow)"}

    Size -->|"Trivial<br/>(&le;2 files, no logic)"| Trivial["lead edits directly<br/>(no review)"]
    Size -->|"Workflow<br/>(.claude/** only)"| DevEx["devex-engineer (Sonnet)<br/>Edits .claude/** &amp; CLAUDE.md<br/>Runs hook unit tests"]
    Size -->|"Small fix / One-layer<br/>(no contract change)"| Dev["developer (Sonnet)<br/>Implements src/** + tests/** + nav docs<br/>Runs build, lint, tests"]
    Size -->|"Cross-layer / UI /<br/>Contract or Package change"| Arch["architect (Opus)<br/>Writes docs/ only<br/>Plan (&le;15 KB) + UX + ADRs"]

    Arch --> Gate1{"Gate 1:<br/>User approves plan?"}
    Gate1 -->|"Feedback (max 1 rev)"| Arch
    Gate1 -->|"Approved"| Dev

    Dev --> Rev["reviewer (Opus / Sonnet)<br/>Read-only quality gate<br/>Review: code, tests, security, UX"]
    DevEx --> Rev

    Rev --> Verdict{"Verdict?"}
    Verdict -->|"CHANGES<br/>(max 2 Re-check loops)"| Dev
    Verdict -->|"APPROVE"| Gate2{"Gate 2 (sprint-review):<br/>User approves commit?"}

    Gate2 -->|"Approved"| Commit["lead commits on branch<br/>(Conventional Commit · never pushes)"]
    Trivial --> Commit
```

## Workspace Architecture

```mermaid
flowchart LR
    subgraph Config["Workspace Control (.claude/settings.json)"]
        Deny["Deny rules<br/>Blocks .env*, keys, force-push,<br/>tools/agent-board/**, bin/obj"]
        Hooks["Deterministic Node Hooks (.mjs)<br/>No LLM cost · unit-tested"]
    end

    subgraph Knowledge["On-Demand Context (kept lean)"]
        Rules["13 Path-Scoped Rules<br/>(.claude/rules/*.md)<br/>Loaded only for files touched"]
        Skills["35 On-Demand Skills<br/>(.claude/skills/*/SKILL.md)<br/>Loaded only when task matches"]
    end

    subgraph Team["5 Agents (.claude/agents/*.md)"]
        L["lead (Sonnet)"]
        A["architect (Opus)"]
        D["developer (Sonnet)"]
        R["reviewer (Opus)"]
        X["devex-engineer (Sonnet)"]
    end

    L -->|"Standalone briefs<br/>(subagents don't see chat)"| A
    L -->|"Standalone briefs"| D
    L -->|"Review: / Re-check:"| R
    L -->|"Workflow briefs"| X

    Rules -.->|"Auto-loaded by path"| Team
    Skills -.->|"Loaded per brief"| Team
    Config -->|"PreToolUse / PostToolUse<br/>Enforced on every tool call"| Team
```

## Agents & On-Demand Skills

Every subagent runs in an isolated context from a standalone brief written by `lead`, loads only the skills needed for its task, and reports in a fixed format (`Outcome`, `Files`, `Checks`, `Open issues`).

| Agent | Model | Owns / Can Edit | Never Touches | On-Demand Skills |
|---|---|---|---|---|
| [lead](../.claude/agents/lead.md) *(main session)* | Sonnet | User communication, sizing, briefs, gates, git commits (only when asked), trivial edits (&le;2 files, no logic) | `.claude/**`, `tools/agent-board/**`, `git push` | `refine-backlog-item`, `feature-workflow`, `sprint-review` |
| [architect](../.claude/agents/architect.md) | Opus *(medium)* | `docs/` only (plans &le;15 KB, ADRs, UX specs, design system, HTML previews) | `src/`, `tests/`, `.claude/` (Bash restricted by hook to preview screenshots only) | `design-feature-plan`, `write-adr`, `evaluate-dependency`, `design-user-flow`, `create-wireframe`, `define-design-system`, `craft-visual-design` |
| [developer](../.claude/agents/developer.md) | Sonnet | `src/**`, `tests/**`, `compose.yaml`, `docker/**`, nav docs (`codebase-tour.md`, READMEs) | `.claude/**`, `tools/agent-board/**`, git commits | **Backend (4):** `add-domain-model`, `add-persistence`, `add-use-case`, `add-api-endpoint`<br/>**Agents Lib (6):** `add-maf-agent`, `add-agent-tool`, `write-agent-prompt`, `configure-llm-provider`, `add-workflow-checkpoint`, `author-maf-skill`<br/>**Frontend (4):** `add-angular-feature`, `build-ui-component`, `add-signal-store`, `consume-agent-stream`<br/>**Tests & Docs (5):** `write-backend-tests`, `create-test-data-builders`, `test-agents-with-fake-llm`, `write-frontend-tests`, `update-codebase-tour` |
| [reviewer](../.claude/agents/reviewer.md) | Opus *(medium; Sonnet for `Re-check:` / 1-layer)* | Read-only quality gate (`Review:` full diff vs `main`; `Re-check:` targeted findings only) | Cannot edit any files | `review-checklist`, `security-review`, `ux-review` |
| [devex-engineer](../.claude/agents/devex-engineer.md) | Sonnet | `.claude/**` (agents, skills, rules, hooks, settings) &amp; workflow sections of `CLAUDE.md` | `src/**`, `tests/**`, `tools/agent-board/**`, `~/.claude/**` | `build-hook`, `author-agent-workflow`, `trim-context` |

## Rules, Hooks & Guardrails

- **13 Path-Scoped Rules ([.claude/rules/](../.claude/rules/))**: Loaded automatically only when touching matching areas — `agents-contracts.md`, `agents-library.md`, `agents-workflow.md`, `angular.md`, `app-layers.md`, `architecture.md`, `csharp.md`, `documentation.md`, `external-tools.md`, `git.md`, `llm-endpoints.md`, `no-shortcuts.md`, and `testing.md`.
- **Deterministic Hooks ([.claude/hooks/](../.claude/hooks/))**, configured in [.claude/settings.json](../.claude/settings.json):
  - `guard-protected-files.mjs` (`PreToolUse` on Edit/Write) — blocks editing secrets, lockfiles, and generated files.
  - `block-hanging-commands.mjs` (`PreToolUse` on Bash) — blocks interactive or hanging shell commands.
  - `guard-git-deletions.mjs` (`PreToolUse` on Bash) — guards destructive git branch and file deletions.
  - `guard-preview-shots-command.mjs` (`PreToolUse` on `architect` Bash) — restricts the architect's shell to preview screenshot commands only.
  - `format-file.mjs` (`PostToolUse` on Edit/Write) — runs `dotnet format whitespace` or Prettier automatically after edits.
- **Hook & Budget Tests ([.claude/hooks/tests/](../.claude/hooks/tests/))**: Unit tests for hook logic, including `workspace-budget.test.mjs` to keep `.claude/` context size bounded.
- **Deny Rules ([.claude/settings.json](../.claude/settings.json))**: Blocks reading/editing `.env`, `.env.*`, `secrets.json`, `*.pfx`, `*.pem`, `*.key`, `tools/agent-board/**`, `bin/`, `obj/`, `node_modules/`, `dist/`, `package-lock.json`, EF generated snapshots, and `git push --force` / `-f`.
