---
name: author-agent-workflow
description: Add or change a Claude agent file, skill, rule or CLAUDE.md workflow section (team table, frontmatter, skill ownership, rule edits, workflow wording).
context: fork
agent: devex-engineer
---

# Author agent workflow files

## Task

$ARGUMENTS

## Precondition

A change to gates, the review loop or ownership needs an ADR from the solution-architect. If the
brief does not cite one, stop and report BLOCKED.

## Agent files (`.claude/agents/<name>.md`)

- Frontmatter: `name`, `description` (<= 300 chars, says when to use it and what it never
  touches), `tools` (least needed), `model`, `skills`, and `effort` only when the plan sets it.
- Body: what it owns, what it never touches, hard rules, report format. Include a no-filler
  rule: verdict and facts first; no preamble, restated brief or closing recap.
- Specialists have no `Agent` tool. Only scrum-master lists `Agent(...)` entries.

## Skills (`.claude/skills/<name>/SKILL.md`)

- Frontmatter: `name`, `description`, `context: fork`, `agent: <owner>`.
- Exactly one owner. Add the skill to the owner's `skills:` list and to the CLAUDE.md team table
  in the same change. Never list one skill under two agents.
- Body <= 6 KB: task (`$ARGUMENTS`), numbered steps, rules. Link to files instead of copying.
- Preloaded skills cost tokens on every spawn of the owner, so cut padding.

## Rules (`.claude/rules/`)

- One topic per file. Path-scoped where possible so it loads only for matching files.
- State the rule and the reason in one line each. No examples that repeat the rule.

## CLAUDE.md

- Only the Claude-workflow parts: team table, hooks, reporting, compact instructions.
- Keep the team table to one row per agent: model, owns, skills. Keep the file within its budget.

## Check

Skill and agent names resolve, every skill has one owner, the table matches the agent files, and
`node --test ".claude/hooks/tests/*.test.mjs"` is green once those tests exist.
