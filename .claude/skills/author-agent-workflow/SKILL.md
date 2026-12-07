---
name: author-agent-workflow
description: Use when adding or changing a Claude agent file, skill, rule or the CLAUDE.md workflow sections.
---

# Author agent workflow files

## Precondition

A change to gates, the review loop or ownership needs an ADR from the architect. If the
brief does not cite one, stop and report BLOCKED.

## Agent files (`.claude/agents/<name>.md`)

- Frontmatter: `name`, `description` (<= 300 chars, says when to use it and what it never
  touches), `tools` (least needed, plus `Skill` when it has skills), `model`, and `effort` only when the
  plan sets it. Never `skills:`: preloaded skills cost tokens on every spawn (ADR 0041).
- Body: a `## Skills` table (`| Skill | Load when |`) headed "Load a skill only when the task
  matches; never preload.", then what it owns, what it never touches, hard rules, report format. Include a no-filler
  rule: verdict and facts first; no preamble, restated brief or closing recap.
- Specialists have no `Agent` tool. Only `lead` lists `Agent(...)` entries.

## Skills (`.claude/skills/<name>/SKILL.md`)

- Frontmatter: `name`, `description` (one sentence starting "Use when", <= 160 chars). No
  `context: fork` or `agent:`: skills load inline, on demand. `disable-model-invocation: true`
  only for skills the user alone should trigger.
- One owner, named in its row of the CLAUDE.md team table; add a row to the owner's `## Skills`
  table in the same change. Each skill belongs to one agent; never list it in a second table.
- Body <= 4 KB: numbered steps, rules. Move long examples to `reference/*.md`, linked from the
  body. Link to files instead of copying.

## Rules (`.claude/rules/`)

- One topic per file, under 200 lines. Path-scoped where possible so it loads only for matching files.
- State the rule and the reason in one line each. No examples that repeat the rule.

## CLAUDE.md

- Only the Claude-workflow parts: team table, hooks, reporting, compact instructions.
- Keep the team table to one row per agent: model, owns, skills. Keep the file within its budget.

## Check

Skill and agent names resolve, every skill has one owner, the table matches the agent files, and
`node --test ".claude/hooks/tests/*.test.mjs"` is green once those tests exist.
