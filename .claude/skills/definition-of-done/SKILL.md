---
name: definition-of-done
description: The ReqMapper definition-of-done checklist. Run it before reporting any feature or significant change as complete, and as part of code review. Each item must pass or be explicitly reported to the user.
context: fork
agent: code-reviewer
---

# Definition of done

## Task

$ARGUMENTS

(If no task is given above, apply this skill to the task in your brief.)

Check each item and report pass/fail with evidence (command output, file link).

## Build and tests

- [ ] `dotnet build ReqMapper.slnx` succeeds with zero warnings (if backend changed).
- [ ] `dotnet test --solution ReqMapper.slnx` passes, including `ReqMapper.ArchitectureTests`.
- [ ] In `src/web`: `npm run lint`, `npm run test:ci`, `npm run build` pass (if frontend changed).
- [ ] No test was skipped, deleted or weakened to make the build pass.

## Code quality

- [ ] No suppressions: search the diff for `#pragma warning`, `SuppressMessage`,
      `eslint-disable`, `@ts-ignore`, `as any`, `: any`, null-forgiving `!`. Each hit is a fail
      unless an ADR allows it.
- [ ] No `TODO`/`FIXME` without an issue or ADR reference; no commented-out code; no debug output.
- [ ] No magic numbers/strings; configuration in options classes.
- [ ] Layer rules respected; agents library has no host dependency.
- [ ] New classes are small, single-purpose, `sealed` unless designed for inheritance, and
      registered explicitly in their project's DI extension.
- [ ] New dependencies (NuGet/npm) are justified, pinned in `Directory.Packages.props` /
      `package.json`, and have an ADR if they shape the architecture.

## Tests

- [ ] Every new behaviour has a test; every business rule has boundary tests.
- [ ] Deterministic agent tools have exhaustive tests; agents are tested with a fake `IChatClient`.
- [ ] Test names read as specifications.

## Documentation and demo-readiness

- [ ] `docs/codebase-tour.md` links to new entry points; links resolve.
- [ ] `docs/architecture.md` updated if structure or flow changed.
- [ ] ADRs written for significant decisions and listed in `docs/adr/README.md`.
- [ ] Public API in `src/Agents/**` has XML docs; package README updated if registration changed.
- [ ] The feature can be demonstrated: sample data or a sample document exists if needed.
- [ ] UI features match their UX spec in `docs/ux/` and `ux-review` approved (the
      verdict comes in your brief; if it is missing, report this item as not verified).

## Git

- [ ] Work is on a feature branch, not `main`.
- [ ] Changes are one logical unit; a Conventional Commit message is proposed.
