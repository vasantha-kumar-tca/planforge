---
name: review-checklist
description: "Use when running a Review: (correctness, boundaries, rules, test-coverage gaps, readability, docs, definition of done, verdict)."
---

# Review checklist

## Gather

`git status`, `git diff`, `git diff main...HEAD`, `git log main..HEAD --oneline`. Read each changed
file in full and the code it calls. Read the backlog item and plan if they were given to you.

## Check, in this order

1. **Correctness**: logic errors, unhandled cases, async/cancellation mistakes, race conditions,
   EF Core tracking mistakes, null handling, off-by-one in hours and capacity maths, every
   acceptance criterion actually met.
2. **Architecture**: the layer table in `.claude/rules/architecture.md`; agents-library
   independence; business logic only in Domain/Application/agent tools; ports and adapters used
   properly; composition explicit.
3. **Design**: SOLID; small cohesive classes and methods; no God classes, helpers, managers or
   service locators; patterns used for a reason and named; no speculative abstractions; no
   duplication.
4. **Rules**: `csharp.md`, `angular.md`, `agents-*.md`, `app-layers.md`, `testing.md`, `no-shortcuts.md`.
   Any suppression, `any`, `!`, skipped test, magic value, debug output or commented-out code
   is a finding. `IgnoreQueryFilters` anywhere except `Persistence/Migrations/` and
   `IngestionRecoveryQueries.cs` and `PlanningRecoveryQueries.cs` is a must-fix: owner filters stay on (ADR 0012, ADR 0026).
5. **Tests and coverage gaps**: list the behaviours that must hold (success paths, every
   validation and business failure, boundaries such as exactly at capacity, zero, empty pool,
   duplicate skills; for agent tools the invariants that prevent over-allocation) and compare with
   the tests. Each missing behaviour is a finding for the dev. Names read as specifications;
   mocks only at ports; no real LLM, network or clock.
6. **Readability and docs**: domain names; a newcomer can follow the main flow; codebase tour,
   architecture doc and ADRs updated where needed.

Then run [the definition of done](reference/definition-of-done.md), and `dotnet build ReqMapper.slnx` / `dotnet test --solution ReqMapper.slnx` and/or the
frontend checks for the changed side, and include the results.

## Output

```
Outcome: APPROVE|CHANGES - <one line>
Files: <files reviewed>
Checks: <results>
Open issues: <none, or the findings below>

Must fix (blocks approval)
1. path/File.cs:42 — problem — why it matters — suggested fix — owner agent

Should fix
...

Consider
...

Security: <summary from security-review, or not applicable>
UX: <ux-review verdict when visual files changed, else not applicable>
Definition of done: <each item pass/fail>
```

APPROVE only with zero must-fix findings and a passing definition of done. Do not report what
the formatter or analyzers already enforce.
