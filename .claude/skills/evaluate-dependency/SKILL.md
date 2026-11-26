---
name: evaluate-dependency
description: Solution-architect skill to evaluate a NuGet or npm package before ReqMapper adopts it - need, licence, maintenance, compatibility with net10.0 or Angular 22, footprint, and whether it may enter the reusable agents library. Required for every new third-party dependency.
context: fork
agent: solution-architect
---

# Evaluate a dependency

## Task

$ARGUMENTS

(If no task is given above, apply this skill to the task in your brief.)

## Questions to answer, with evidence (links)

1. **Need**: what problem does it solve? Could the BCL, ASP.NET Core, `Microsoft.Extensions.*`,
   Angular or a few lines of our own code do it clearly enough?
2. **Licence**: must be permissive (MIT, Apache-2.0, BSD). Reject commercial or
   source-available licences and packages that recently changed licence
   (e.g. FluentAssertions 8+, MediatR 13+, AutoMapper 15+) unless the user approves.
3. **Maintenance**: last release date, release cadence, open issues, number of maintainers,
   download counts.
4. **Compatibility**: supports `net10.0` (or netstandard2.0) / Angular 22 and current TypeScript;
   no conflict with versions pinned in `Directory.Packages.props` / `package.json`.
5. **Footprint**: transitive dependencies it brings in.
6. **Boundary**: which project may reference it. The agents library (`src/Agents/**`) may only
   take Microsoft Agent Framework, `Microsoft.Extensions.AI*` and `Microsoft.Extensions.*`
   abstractions; anything else there needs an explicit ADR.

## Output

```
Package: <id> <version>   Verdict: ADOPT | AVOID | ADOPT WITH CONDITIONS
Need / alternatives: ...
Licence: ...
Maintenance: ...
Compatibility: ...
Allowed in: <project(s)>
Conditions: ...
```

If adopted, record it in the plan and in an ADR when it shapes the architecture. Pin the
version in `Directory.Packages.props` (NuGet) or `package.json` (npm, via `npm install`).
