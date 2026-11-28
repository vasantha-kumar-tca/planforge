---
name: trim-context
description: Cut always-loaded Claude context (CLAUDE.md, rules, agent files, preloaded skills, reports) without losing rules. Use for filler passes and size-budget fixes under .claude.
context: fork
agent: devex-engineer
---

# Trim context

## Task

$ARGUMENTS

## Steps

1. Measure first: list byte sizes of the targeted files and the budget each must meet (from
   the plan or `workspace-budget` tests). Record before and after.
2. Classify every paragraph: **rule** (changes behaviour), **reason** (why, one line), or
   **filler** (preamble, restated brief, recap, repeated example, hedging, tutorial text).
3. Delete filler. Compress reasons to one line. Replace copied code or tables with a link to
   the file that holds them. Merge duplicates into the one file that owns them.
4. Move rarely needed detail out of always-loaded files into path-scoped rules or skill bodies
   loaded on demand, not into new always-loaded files.
5. Keep every rule. Do not drop a constraint, gate, ownership statement or ban to hit a number;
   if a budget cannot be met without losing a rule, stop and report BLOCKED with the figures.
6. Check cross-references still resolve (skill names, rule paths, ADR numbers, links).
7. Re-measure and run `node --test ".claude/hooks/tests/*.test.mjs"` when it exists.

## Rules

- Terse wording: imperative, short sentences, no emphasis padding.
- Briefs and rules stay complete; only padding goes.
- Do not change workflow semantics. That needs an ADR from the solution-architect.
- Human docs under `docs/` are out of scope unless the brief names the file.
- Report before/after sizes per file, verdict first, no recap.
