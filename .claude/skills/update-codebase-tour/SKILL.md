---
name: update-codebase-tour
description: Use when a change adds, moves or removes a place a newcomer should look, or adds an ADR (tour, READMEs, ADR index).
---

# Update the codebase tour

Run this after your own change, from its added, moved and removed files:

1. **`docs/codebase-tour.md`**: for each new entry point a newcomer should open (feature folder,
   use case, endpoint group, agent, tool, workflow, Angular page or store), add one line under
   the matching section, in reading order:
   `- [Name](relative/path): one sentence on why to open it.`
   Remove or fix lines that point to moved or deleted files. Do not add every file: only entry
   points.
2. **`CLAUDE.md` repository map**: only if a project was added, removed or renamed.
3. **`src/Agents/*/README.md`**: only if `Add...` registration, required ports or options changed.
   Show the registration snippet; keep it short.
4. **`docs/adr/README.md`** (when an ADR was added or its status changed): exactly one row per
   `docs/adr/NNNN-*.md` (not `0000-template.md`), sorted by number:
   `| NNNN | [Title](NNNN-file-name.md) | Status |`, title and status from the ADR. A
   `Superseded by NNNN` status must point to an existing ADR that names what it supersedes.
   Report mismatches, duplicate numbers or names not matching `NNNN-kebab-case.md`; never edit
   accepted ADR bodies.
5. **Check links**: for every relative link in the files you touched, confirm the target exists
   (Glob). Fix or report broken ones.

Rules: follow `.claude/rules/documentation.md`; no code pasted into docs; one line per entry;
anything needing judgement (rewording architecture, new diagrams) goes under `Open issues` for
the architect instead of done.

Report under `Files:`/`Open issues:`: docs updated, links you could not resolve.
