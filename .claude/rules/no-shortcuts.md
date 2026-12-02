# No shortcuts

Applies to all work; the codebase is read and demoed. If one of these is needed, ask the user or record an ADR.

## Never

- Suppress a warning, analyzer or lint rule in code (`#pragma warning disable`,
  `[SuppressMessage]`, `// eslint-disable`, `@ts-ignore`, `as any`, `!`). Fix the cause.
- Disable, skip or weaken tests, hooks, or build checks to get green.
- Hard-code values that belong in configuration or constants (URLs, model names, hours, limits).
- Put business logic in endpoints, Angular components, EF configurations, or prompts.
- Let the LLM do arithmetic or enforce constraints that C# can check deterministically.
- Create "God" classes, `Util`/`Manager`/`Common` dumping grounds, or service locators.
  `Helpers/<Feature>/` allowed in `ReqMapper.Application` only (ADR 0038): classes named for what
  they do, never `*Helper`, one responsibility.
- Catch and ignore exceptions; return `null` to signal failure where a `Result` is expected.
- Duplicate code instead of extracting it, or extract prematurely for a single use.
- Leave commented-out code, debug output (`Console.WriteLine`, `console.log`), unused files or dependencies.
- Add a NuGet or npm package without saying why in the change summary (ADR if architectural).
- Mix unrelated changes (refactor + feature) in one change.
- Add fake data paths that look real ("mock" responses in production code).
- Edit generated files, lock files by hand, or files under `bin/`, `obj/`, `dist/`, `node_modules/`.

## Always

- Name things so the code reads like the domain: `ResourcePool`, `CapacityPolicy`,
  `SkillGap`, `TechBlueprint`. Avoid abbreviations except well-known ones (`Id`, `Dto`, `Api`).
- Keep functions small and at one level of abstraction.
- Leave code a little cleaner than you found it, within task scope.
- When unsure whether something is a shortcut, assume it is and ask.
- Bound every wait/poll loop (max attempts or time); fail clearly on expiry.
- Stop what you started (shells, servers, watchers) before reporting; list survivors in `Open issues:`.
- Never wait on stdin: use `--yes`, `</dev/null`, an explicit `timeout`. A hook blocks `python`, `py`, `pip`, `wmic`.
