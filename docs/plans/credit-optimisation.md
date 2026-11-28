# Plan: Credit optimisation for the Claude agent team

Approved at gate 1 (2026-11-28), [ADR 0022](../adr/0022-token-budget-workflow-for-the-agent-team.md). Scope: `.claude/**`, `CLAUDE.md`, `.gitignore`; not product code or `tools/agent-board/**`. Declined: WIP commits.

## 1. Goal

Fewer tokens per feature, same quality; new sessions resume from a digest, not re-exploration.

- AC1 Node hooks record every subagent run per branch. No LLM writes to the record.
- AC2 Every new, resumed, cleared or compacted session starts with a digest <= 2,400 chars.
- AC3 A review cannot start until the feature is complete and checks are green.
- AC4 Re-checks run on Sonnet, cover only the listed findings; at most 2 before the user decides.
- AC5 Dev agents fix their own red checks before returning.
- AC6 Always-loaded context (CLAUDE.md, global rules, preloaded skills, reports) shrinks; budget tests keep it small.
- AC7 `devex-engineer` owns `.claude/**` and the Claude-workflow parts of `CLAUDE.md`.
- AC8 Runs are recorded at start. One that never finishes (e.g. usage limit) shows as **INTERRUPTED** in the next digest, with files changed since start and "re-brief the agent". A run in progress in the same session is never flagged.
- AC9 A large resumed/forked session gets a digest line recommending `/clear` or a new session; scrum-master and feature-workflow advise it after a usage-limit stop and between features.
- AC10 Every agent file has a no-filler rule (verdict and facts first; no preamble, restated brief or recap); `.claude/**` prompts get a filler pass within budget limits; scrum-master.md has a Communication section; docs-sync and `Re-check:` run at `effort: low`; human docs are written once, in full, by their owner.
- AC11 Committed `.claude/settings.json` sets `autoCompactWindow: 180000` for `claude-opus-5-5` (`modelSettings`), after checking the Claude Code settings docs that `modelSettings` is honoured at project scope. If it is not, use the documented alternative (e.g. an `env` setting) or report BLOCKED. Checked 2026-11-28: the [settings reference](https://code.claude.com/docs/en/settings-reference#autocompactwindow) gives `autoCompactWindow` and `modelSettings` scope "Any file", so the top-level key used is honoured at project scope but applies to every model, not only `claude-opus-5-5`.

## 2. Findings (ADR 0022)

Main context 66 % (peak 754k); rereads; big rules/preloads/plans/reports; uncapped reviews; main-only Stop hook; unrecorded cut-off runs; filler. Sources: [costs][c], [sub-agents][s], [memory][m], [hooks][h], [skills][k].

## 3. Design

### A. Zero-credit progress record

| Event | Script | Effect |
|---|---|---|
| PreToolUse `Agent` | `review-gate.mjs` | append `started` (schema fields + `startSnapshot`) |
| PostToolUse `Agent` | `record-agent-run.mjs` | by `tool_use_id` -> `completed`; `status: "async_launched"` -> `background` + `agentId` |
| PostToolUseFailure `Agent` | `record-agent-run.mjs` | by `tool_use_id` -> `failed` + `error` |
| SubagentStop | `verify-subagent.mjs` | by `agent_id` on `background` -> `completed` from `last_assistant_message` |

- `tool_use_id` is in all three inputs ([hooks][h]); sameness unstated (smoke test). No start entry -> append a full one.
- Recording sits in the gate (same-event hooks run in parallel, [hooks][h]; a separate script would record denied calls). Decide, then record (`ask` -> `viaPrompt: true`); fails open.
- `findInterrupted(entries, {source, session_id})` (pure): `started` is flagged unless `compact` in the same `sessionId` (only auto-compact can occur mid-run). `background`: only on `startup|resume|fork`. `viaPrompt`: "not run or interrupted (permission prompt)". Cleared by a later `completed` for that agent.
- `startSnapshot`: porcelain path -> `git hash-object` (no `-w`). Changed = dirty now and new or re-hashed; cap 10; "changed since start".
- Truth: `.claude/progress/<branch-slug>.json` (`feat/x` -> `feat--x`) + rendered `.md` sheet. Git-ignored; guard hook blocks Claude edits.

Schema v1:
```json
{"schemaVersion":1,"branch":"feat/x","plan":"docs/plans/x.md|null","entries":[{"seq":1,"toolUseId":"","sessionId":"","agentId":"|null",
"status":"started|background|completed|failed|interrupted","viaPrompt":false,"at":"ISO","finishedAt":"ISO|null","agent":"","description":"",
"step":"design|ux|build|test|review|ux-review|docs|devex|other","reviewKind":"review|recheck|null",
"outcome":"DONE|BLOCKED|APPROVE|CHANGES|UNKNOWN|null","summary":"<=300 chars","model":"","tokens":0,"startSnapshot":{"path":"blob-sha"},
"files":{"changed":0,"top":["path (+a/-d)"]},"checks":{"backend|frontend|hooks":"green|red|stale|n/a"}}]}
```
`files`: `git diff --numstat HEAD` + untracked. `outcome`: report line 1. `plan`: first `docs/plans/*.md` seen.

`derivePhase(entries, checks)` (pure, not stored); interrupted overrides: "re-brief <agent> to continue "<description>"; partial changes in <files>". Build implies Gate 1.

| Last state | Phase | Next |
|---|---|---|
| none | `start` | refine-backlog-item -> solution-architect |
| design/ux only | `design` | Gate 1 (ux-designer first for UI) |
| build after last review | `build`/`fix` | test-engineer (if plan), else Review |
| test after last build | `test` | Review: |
| review CHANGES | `review` | owner fixes -> Re-check: (n/2) |
| all APPROVE | `review-approved` | docs-sync |
| docs after approval | `done` | Gate 2 -> commit on request |

Digest (`session-digest.mjs`, `startup|resume|clear|compact|fork`): `additionalContext` <= 2,400 chars (spill 10,000, [hooks][h]); one line if empty. PostToolUse returns a <= 200-char `phase -> next`.
```
Progress (feat/x) · phase: build · plan: docs/plans/x.md §6
INTERRUPTED: #6 frontend-dev "Build step 4". Next: re-brief; partial changes in src/web/.../plan.store.ts
Resumed 182k tokens (cache write ~$1.14). Prefer /clear or a new session.
```
Large-resume (AC9): `resume`/`fork`, `context_tokens` >= `LARGE_RESUME_TOKENS` (150,000) + `estimated_cache_write_usd` (>= 2.1.251, [hooks][h]); absent -> none. Not `transcript_path` size (holds compacted content).

### B. Review gate (`review-gate.mjs`)

For `code-reviewer`, and `ux-designer` with `UX review:`/`UX re-check:`; others only recorded.

| Check | Rule | Outcome |
|---|---|---|
| Prefix | `Review:`/`Re-check:` (or UX forms) | `deny` |
| Complete | build entry; with plan, test-engineer after last build | `deny` naming step |
| Green | `checkStatus()` per tree fingerprint; stale -> run (900 s) | red -> `deny` + summary |
| Brief | `Re-check:` has `Findings to re-check:` | `deny` |
| Cap | >= 2 re-checks since `Review:`, or a 2nd `Review:` | `ask` |
| Model | `Review:` -> `opus`; `Re-check:` -> `sonnet`, `effort: low` | `allow` + `updatedInput` |

`updatedInput` replaces the input, so echo all fields ([hooks][h]); per-call values beat frontmatter ([sub-agents][s]). feature-workflow §5: `Review:`, fixes, `Re-check:`; no DoD re-check. code-reviewer **Re-check mode**: listed hunks, verdict per finding, <= 150 words.

### C. Context trimming

1. Drop "read CLAUDE.md / rules first" from five agent files; Grep the blueprint by section.
2. `architecture.md` `paths: ["src/**","tests/**","docs/architecture.md","docs/adr/**","docs/plans/**","Directory.Packages.props","*.slnx"]`; no-shortcuts <= 2 KB, git <= 1 KB; global <= 3.5 KB.
3. CLAUDE.md <= 7 KB: one team table, hooks, **Reporting**, **Compact instructions** ([costs][c]).
4. Report: `Outcome: DONE|BLOCKED|APPROVE|CHANGES - <line>`/`Files:`/`Checks:`/`Open issues:`, <= 250 words (400 first `Review:`); bad format -> block once.
5. Preload stays; SKILL.md <= 8 KB + on-demand `reference/*.md` ([skills][k]), first `configure-llm-provider`; <= 20 KB per agent.
6. Descriptions: agent <= 300 chars, skill <= 200.
7. Briefs cite plan sections; plans <= 15 KB; "revise §N".
8. Deny Read: `bin`, `obj`, `node_modules`, `dist`, `.angular`, `coverage`, `package-lock.json`, migration designer/snapshot files.
9. `verify-subagent.mjs`, own side: backend-dev, ai-agent-engineer -> backend; frontend-dev -> frontend; test-engineer -> changed; devex-engineer -> hooks. Red -> `decision: "block"`; guard 3 per `agent_id`; build lock.
10. scrum-master (+ feature-workflow): `git diff --stat` only; trust the digest; after a limit stop, commit, Gate 2 or between features prefer `/clear`/new session to `--resume`/`--continue`; on INTERRUPTED re-brief first.
11. **Concise writing (user-approved).**
    - Machine-facing text (reports, briefs, plans, sheet, `.claude/**` prompts) is terse. Each agent file: "No preamble, no restating the brief, no closing recap. Verdict and facts first."
    - Filler pass on `.claude/**` (loaded per spawn); `workspace-budget` enforces.
    - Briefs stay complete; only padding goes (vague briefs cause rework).
    - Human docs (ADRs, tour, READMEs, UX specs): written once, complete, plain (`documentation.md`). **No "terse draft, cheaper model expands" step**: the expander lacks the reasoning and invents rationale; a 2nd pass costs more on short docs; ownership splits.
    - Effort precedence: `CLAUDE_CODE_EFFORT_LEVEL` > per-call Agent `effort` (non-fork, >= 2.1.292) > frontmatter `effort` > session, so never set the env var ([sub-agents][s], [env-vars][e]). docs-sync low; gate sets low on `Re-check:`; test-engineer per Q6. No per-subagent thinking budget ([sub-agents][s]); `MAX_THINKING_TOKENS` is session-wide: unused.
    - Main session: `agent` mode replaces the default system prompt ([sub-agents][s]); whether output styles ([output-styles][o]) apply is **unconfirmed**. So scrum-master.md gets a <= 600-char **Communication** section: result first, <= 5 lines per status, no recap; full detail for gates, errors, questions. Built-in `Concise` only if smoke-tested.

Models (Q1, Q6): ux-designer Sonnet (Opus per call for design-user-flow); ai-agent-engineer Sonnet (Opus per call for hard design, e.g. workflow, checkpoints); code-reviewer Opus/Sonnet per prefix; docs-sync Haiku, `effort: low`; test-engineer `effort: low`; devex-engineer Sonnet; rest unchanged.

### D. Other sinks

Shared `checks.mjs` (no double builds; verify-on-stop gains `hooks`). Tokens per agent in sheet. Follow-up: indexes for the two old plans. User: lower `autoCompactWindow`.

## 4. Hook contracts

| Script | Event | Reads | Outputs |
|---|---|---|---|
| `review-gate.mjs` | PreToolUse `Agent` | `session_id`, `tool_use_id`, `tool_input.*`, progress, checks | `allow`+`updatedInput`/`deny`/`ask`; `started` |
| `record-agent-run.mjs` | PostToolUse(+Failure) `Agent` | `tool_use_id`, `tool_response.{status,agentId,content,resolvedModel,totalTokens}`, `error` | closes entry |
| `verify-subagent.mjs` | SubagentStop | `agent_type`, `agent_id`, `stop_hook_active`, `last_assistant_message` | `block`/exit 0; closes `background` |
| `session-digest.mjs` | SessionStart | `session_id`, `source`, `context_tokens`, `estimated_cache_write_usd` | marks interrupted; digest |
| `verify-on-stop.mjs` | Stop | unchanged | also `lastRun` |

Modules: `lib.mjs` (`branchSlug`, `withLock`, `writeJsonAtomic`), `checks.mjs`, `progress-store.mjs` (I/O, `snapshotTree`, `changedSince`), `progress-model.mjs` (pure: `derivePhase`, `findInterrupted`, `renderDigest`, `decideReviewGate`). Fail open (exit 0 + `systemMessage`) except gate ("gate error" -> deny).

## 5. Tests (`node --test ".claude/hooks/tests/*.test.mjs"`, built-in)

- progress-model: phases, outcomes, 2,400 cap at 50 entries, slugs; `findInterrupted` per source/session (same-session compact unflagged), `background`, `viaPrompt`, later completion clears, phase override; large-resume >= 150k, resume/fork, fields present.
- review-gate: each deny; allow echoes fields + `model` (+ low effort on `Re-check:`); `ask` at 3rd re-check, 2nd `Review:`; pass-through `started`, deny none, `ask` `viaPrompt`, recording error keeps decision.
- record-agent-run / session-digest (temp repo): id match, fallback, `failed`, background close; lock; start, edit 2 files, no Post -> INTERRUPTED with exactly those (pre-dirty unchanged excluded).
- verify-subagent: side, loop guard, format block.
- workspace-budget: C2-C6 limits; one owner per skill; AC10 (no-filler rule per agent file, Communication <= 600 chars, docs-sync low, no `CLAUDE_CODE_EFFORT_LEVEL` in settings).
- Smoke: `/hooks`; same `tool_use_id`; 3rd re-check -> `ask`; killed run -> INTERRUPTED; re-check effort; `outputStyle` in `agent` mode.

## 6. Work breakdown

0. **Done** [solution-architect, user-approved one-off] `devex-engineer.md` from §7; in scrum-master's `Agent(...)` and team table. Restart.
1. [devex-engineer · author-agent-workflow] Its skills, CLAUDE.md team table, `.gitignore`; `autoCompactWindow` setting. (AC7, AC11)
2. [devex-engineer · build-hook] `checks.mjs`, verify-on-stop refactor; tests. (AC5)
3. [devex-engineer · build-hook] progress-model/store, gate as pass-through recorder, record-agent-run, session-digest, settings, guard; tests. (AC1, AC2, AC8, AC9)
4. [devex-engineer · build-hook] verify-subagent; tests. (AC5, AC6, AC8)
5. [devex-engineer · build-hook] Gate checks incl. re-check effort; tests. (AC3, AC4, AC8, AC10)
6. [devex-engineer · author-agent-workflow] feature-workflow loop, session rule; scrum-master C10 + Communication; re-check mode; plan size; no-filler rule per agent; "human docs once" in doc owners. (AC3, AC4, AC8, AC9, AC10)
7. [devex-engineer · trim-context] C1-C3, C5, C6, C8, C11 filler pass, models/effort (after Q1, Q6); budget test. (AC6, AC10)
8. [docs-sync · update-adr-index] ADR 0022 row; on acceptance 0007 -> "Superseded in part by 0022".
9. [docs-sync · update-codebase-tour] "Claude workspace": `.claude/hooks/`, sheet.
10. [code-reviewer] One `Review:` over 2-7, gate live.

## 7. devex-engineer

`model: sonnet`; `tools: Read, Grep, Glob, Edit, Write, Bash`; description <= 300 chars (owns `.claude/**`, Claude-workflow CLAUDE.md; not product code). Not `src/**`, `tests/**`, `tools/agent-board/**`, `~/.claude/**`, progress/state. Hooks: Node ESM, no LLM, Windows-safe; pure logic tested; workflow rules need an ADR; no filler. Skills (fork, <= 6 KB): `build-hook`, `author-agent-workflow`, `trim-context`.

## 8. Risks and open questions

Risks: write races (`withLock`); slow gate (only stale); extra turn on bad format; hook-field drift (fail-open); parallel edits in "changed since start"; declined `ask` leaves `viaPrompt`; Read-deny misses Grep/`cat`; over-terse briefs; low-effort re-checks (findings only; `Review:` stays Opus).

Answered (user, gate 1):
1. ux-designer Sonnet (Opus per call for design-user-flow); ai-agent-engineer Sonnet (Opus per call for hard design, e.g. workflow, checkpoints).
2. Git-ignore `.claude/progress/`: yes.
3. `ask` at the re-check cap: yes.
4. Small fix with shipped tests skips test-engineer: yes.
5. solution-architect bootstraps the agent (step 0).
6. test-engineer `effort: low`: yes.

Unconfirmed: fork skills in owner; `updatedInput` without `allow`; path rules in subagents; same `tool_use_id` Pre/Post; output styles in `agent` sessions; `effort` via `updatedInput` (fallback: frontmatter).

## 9. Expected savings

Of ~720M tokens: main 25-35 %; architect 3-5 %; dev agents 3-5 %; reviews 1-2 %; C11 concise writing + effort 2-4 % (overlaps C4). Total ~32-48 %.

[h]: https://code.claude.com/docs/en/hooks
[s]: https://code.claude.com/docs/en/sub-agents
[k]: https://code.claude.com/docs/en/skills
[m]: https://code.claude.com/docs/en/memory
[c]: https://code.claude.com/docs/en/costs
[o]: https://code.claude.com/docs/en/output-styles
[e]: https://code.claude.com/docs/en/env-vars
