---
name: update-codebase-tour
description: Docs-sync recipe for keeping ReqMapper's navigation docs current after a feature - add, fix or remove entries in docs/codebase-tour.md, update the CLAUDE.md repository map and src/Agents package READMEs when projects or registrations change, and verify every relative link resolves. Mechanical updates only.
context: fork
agent: docs-sync
---

# Update the codebase tour

## Task

$ARGUMENTS

(If no task is given above, apply this skill to the task in your brief.)

You receive a list of added, moved and removed files. Then:

1. **`docs/codebase-tour.md`**: for each new entry point a newcomer should open (feature folder,
   use case, endpoint group, agent, tool, workflow, Angular page or store), add one line under
   the matching section, in reading order:
   `- [Name](relative/path): one sentence on why to open it.`
   Remove or fix lines that point to moved or deleted files. Do not add every file: only entry
   points.
2. **`CLAUDE.md` repository map**: only if a project was added, removed or renamed.
3. **`src/Agents/*/README.md`**: only if `Add...` registration, required ports or options changed.
   Show the registration snippet; keep it short.
4. **Check links**: for every relative link in the files you touched, confirm the target exists
   (Glob). Fix or report broken ones.

Rules: follow `.claude/rules/documentation.md`; no code pasted into docs; one line per entry;
anything needing judgement (rewording architecture, new diagrams) is listed in your report for
the solution-architect instead of done.

Report: files updated, entries added/removed, links you could not resolve.
