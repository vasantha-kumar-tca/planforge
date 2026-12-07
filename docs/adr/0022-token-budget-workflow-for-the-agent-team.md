# 0022. A token-budget workflow for the Claude agent team

- **Status**: Superseded in part by [ADR 0025](0025-agents-report-their-own-checks-instead-of-gate-hooks.md)
  (parts 1, 2 and 3, the hooks, are replaced); parts 4 and 6 superseded in part by
  [ADR 0041](0041-lean-agent-team-and-on-demand-skills.md) (no skill preloading, no `docs-sync`); part 5 still stands
- **Date**: 2026-11-28
- **Supersedes in part**: [ADR 0007](0007-claude-code-workspace.md). Two parts are replaced: "the
  architecture, no-shortcuts and git rules always apply" (architecture becomes path-scoped), and
  "review at feature completion" (it gains a hook-enforced gate). The rest of 0007 still stands.
  0007's status line reads "Superseded in part by ADR 0022".

## Context

The Claude agent team spent about 720M tokens on two features. About two thirds of that was the
Opus main session re-reading a context that grew to 754k tokens. Other causes:

- Agents were told to read files they already load (CLAUDE.md, rules).
- Large plans and skills were loaded whole.
- Reviews ran on Opus with no limit (one change had five passes), sometimes before the feature
  was complete.
- Red checks inside subagents came back through the main session, because the Stop hook only
  runs there.

There was no record of progress, so every new session explored the repository again. If the
session usage limit cut off a subagent, nothing recorded the run, and its partial edits sat in
the working tree with no explanation.

Forces:
- Quality must not drop.
- Anything that must be correct stays deterministic, not LLM output (golden rule 3, applied to
  the tooling itself).
- The setup must stay readable for people who study it.

Plan: [docs/plans/credit-optimisation.md](../plans/credit-optimisation.md).

## Decision

We run the agent team on an explicit token budget, enforced by Node hooks rather than by
instructions alone.

1. **Progress record without LLM writes.** Hooks keep one entry per subagent run in
   `.claude/progress/<branch>.json`, with a sheet rendered next to it:
   - The PreToolUse `Agent` hook (inside the review-gate script, after its decision) records the
     run as `started`. The entry holds the session id, the agent, the description, the branch,
     and a snapshot of `git status --porcelain` paths and their hashes.
   - PostToolUse and PostToolUseFailure close the entry by matching `tool_use_id`. Background
     runs are closed by SubagentStop, matching `agent_id`. Each closed entry gets the outcome, a
     summary, the tokens, the changed files and the check status.

   The phase and next step are computed from the record. A SessionStart hook injects a digest of
   ≤ 2,400 chars:
   - A `started` entry that never finished is shown as **INTERRUPTED**, with the files changed
     since its snapshot and "re-brief <agent> to continue <description>". A run in the same
     session after a compact is never flagged.
   - On a resume of a large session (`context_tokens`), the digest recommends `/clear` or a new
     session, which the scrum-master also does after a usage-limit stop.

   The folder is git-ignored and only hooks write to it.
2. **Review gate.** A PreToolUse hook on `Agent` handles calls to `code-reviewer` and the
   `ux-designer` review:
   - It denies a review until the build steps (and test steps, when a plan exists) are recorded
     and the checks are green for the current tree.
   - It requires a `Review:` or `Re-check:` prefix at the start of either the description or
     the prompt.
   - It sets the model through `updatedInput`: Opus for a first review, Sonnet for a re-check.
   - After two re-checks, or on a second first review, it returns `ask`, so the user decides
     through the permission prompt.
3. **Agents check their own work.** A SubagentStop hook runs the build and tests for the dev
   agent's own side and blocks it until they are green, with a loop guard. It also checks a
   mandatory short report format.
4. **Context budget.**
   - Rules are path-scoped unless they are truly global, and global rules are kept tiny.
   - CLAUDE.md is ≤ 7 KB with one team table.
   - Each SKILL.md is ≤ 8 KB, with detail in on-demand `reference/` files.
   - Agent and skill descriptions are short.
   - Plans are ≤ 15 KB, and briefs cite plan sections.
   - Generated files are Read-denied.
   - A Node budget test enforces the numbers.
   - The committed `.claude/settings.json` sets a top-level `autoCompactWindow: 180000`. The
     [settings reference](https://code.claude.com/docs/en/settings-reference#autocompactwindow)
     gives both `autoCompactWindow` and `modelSettings` the scope "Any file", so either works at
     project scope; the top-level key applies to every model, and a per-model
     `modelSettings.<model>.autoCompactWindow` (Claude Code v2.1.288+) would override it.
5. **Ownership.** A new Sonnet agent, `devex-engineer`, owns `.claude/**` and the Claude-workflow
   sections of `CLAUDE.md`, with the skills `build-hook`, `author-agent-workflow` and `trim-context`.
   The hooks are tested with `node --test ".claude/hooks/tests/*.test.mjs"`, which the Stop hook
   also runs.
6. **Concise writing.** Text that only agents read (reports, briefs, plans, the progress sheet and
   the `.claude/**` prompts) is terse: every agent file says "no preamble, no restating the
   brief, no closing recap; verdict and facts first". Briefs still carry everything the agent
   needs; only padding goes. Docs that people read (ADRs, the codebase tour, READMEs, UX specs)
   are written once, complete and plain, by their owner. Mechanical runs (docs-sync, re-checks)
   use `effort: low`. The scrum-master gets a short Communication section in its agent file,
   because the main session runs as an agent and an output style may not apply there.

## Alternatives considered

- **Instructions only (no hooks).** This is cheap to write. But the measured overrun happened
  with instructions already in place, and an LLM following "at most two re-checks" is not
  deterministic.
- **An LLM-written progress file (the scrum-master or docs-sync updates it).** Every update
  costs tokens and can drift from the truth. The hook input already carries the facts.
- **Commit the progress record.** It would be durable and shared. But it dirties the tree after
  every run, breaks the clean-tree checks and conflicts across branches. The sprint review and
  commit body keep the durable summary.
- **A separate PreToolUse script for start recording.** It would be simpler to read, but hooks
  on one event run in parallel, so it could not see the gate's decision. A denied review would
  then leave a phantom `started` entry.
- **Automatic or offered checkpoint (WIP) commits when a run is cut off.** The user declined
  this. The interrupted flag and the changed-files list explain partial edits without adding
  commits.
- **Drop `skills:` preloading for on-demand skill loading.** It would save more, but whether a
  `context: fork` skill invoked inside its owner works is unconfirmed, and it changes ADR 0007's
  ownership model. Slimming the preloaded skills gets most of the saving with no such risk.
- **Write human docs as a terse draft, then let a cheaper model expand them.** It looks cheaper,
  but the expanding model does not have the reasoning behind the decision and tends to invent a
  rationale. On short docs the second pass costs more than writing once. It also splits ownership
  of one document between two agents.
- **Force every subagent onto one model (`CLAUDE_CODE_SUBAGENT_MODEL_FORCE`).** It is simple, but
  it loses the per-role choice that keeps design and first reviews strong.

## Consequences

- Positive:
  - A smaller main context and fewer, cheaper reviews (about 30–45 % fewer tokens, estimated in
    the plan).
  - Sessions resume from a digest, so `/clear` between features, or a new session after a
    usage-limit stop, is safe.
  - A run cut off by the usage limit is visible next time, together with its partial edits.
  - Token use per agent becomes visible in the progress sheet.
- Negative:
  - More hook code to maintain.
  - The gate may run a build before a review.
  - Hooks depend on Claude Code's hook input fields (`tool_input`, `tool_response`,
    `tool_use_id`, `agent_type`, `context_tokens`), which can change between versions. The docs
    show `tool_use_id` in both Pre and Post, but do not say in words that the value is the same,
    so a smoke test checks it. The hooks read fields defensively and fail
    open, except the gate, which fails closed.
  - The record is per machine.
- Easier later: a cost dashboard, or more gates, such as UX review before Gate 2.
- Harder later: changing the workflow means changing the hooks and their tests too.
- Enforcement:
  - The hooks themselves.
  - `node --test ".claude/hooks/tests/*.test.mjs"`, including `workspace-budget.test.mjs`, run by the Stop
    hook and by SubagentStop for `devex-engineer`.
  - The code-reviewer checklist.
