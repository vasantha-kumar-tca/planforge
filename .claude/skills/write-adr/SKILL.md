---
name: write-adr
description: Write an ADR in docs/adr when a decision adds a project or package, changes layer dependencies, sets a pattern, departs from a rule in .claude/rules, or supersedes an earlier ADR.
context: fork
agent: solution-architect
---

# Write an ADR

## Task

$ARGUMENTS

1. List `docs/adr/` and take the next number (four digits, e.g. `0008`).
2. Copy `docs/adr/0000-template.md` to `docs/adr/NNNN-kebab-case-title.md`.
3. Fill every section:
   - **Status**: `Proposed` while the user has not approved; `Accepted` once approved.
   - **Context**: the problem and the forces (constraints, requirements, trade-offs), in plain
     words a newcomer understands without the conversation.
   - **Decision**: what we do, stated actively ("We use ...").
   - **Alternatives considered**: at least two, each with why it was not chosen.
   - **Consequences**: positive, negative, and what it makes easier or harder later. Include how
     it is enforced (architecture test, analyzer, lint rule, review checklist).
4. If it supersedes an ADR, set the old one's status to `Superseded by NNNN` (the only edit
   allowed to an accepted ADR) and link both ways.
5. Add a line to `docs/adr/README.md`: `| NNNN | [Title](NNNN-title.md) | Status |`.
6. If the decision changes a rule, update the matching `.claude/rules/*.md` file and any
   enforcement (`.editorconfig`, `eslint.config.js`, architecture tests) in the same change.

Keep it under one page. Link to code rather than pasting it.
