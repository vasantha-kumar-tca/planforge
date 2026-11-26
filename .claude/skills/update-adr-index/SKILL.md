---
name: update-adr-index
description: Docs-sync recipe for keeping docs/adr/README.md in sync with the ADR files - one row per ADR with number, linked title and current status, sorted by number, and cross-checks for superseded ADRs. Mechanical updates only.
context: fork
agent: docs-sync
---

# Update the ADR index

## Task

$ARGUMENTS

(If no task is given above, apply this skill to the task in your brief.)

1. List `docs/adr/NNNN-*.md` (exclude `0000-template.md` and `README.md`).
2. For each file read the H1 title and the `Status` line.
3. Make `docs/adr/README.md` contain exactly one table row per ADR, sorted by number:
   `| NNNN | [Title](NNNN-file-name.md) | Status |`
4. Cross-check: an ADR marked `Superseded by NNNN` must point to an existing ADR, and that ADR
   should mention what it supersedes. Report mismatches; do not edit ADR bodies.
5. Report duplicate numbers or files whose name does not match `NNNN-kebab-case.md`.

Report: rows added, changed or removed, and any inconsistencies found.
