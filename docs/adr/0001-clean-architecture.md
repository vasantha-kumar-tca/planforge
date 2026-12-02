# 0001. Clean Architecture for the application

- **Status**: Superseded in part by [0038](0038-application-contracts-project-and-category-feature-layout.md)
- **Date**: 2026-11-26

## Context

ReqMapper is both a working tool and a showcase: people will read the code to learn how it
works and to demo it. The code must be easy to navigate, and business rules (capacity, skill
matching) must be testable without a database, web server or LLM.

## Decision

We split the application into four projects with dependencies pointing inwards:
`ReqMapper.Domain` ← `ReqMapper.Application` ← `ReqMapper.Infrastructure` / `ReqMapper.Api`.
Inside Application, Infrastructure and Api, code is grouped by feature folder.
The allowed references are listed in `.claude/rules/architecture.md`.

## Alternatives considered

- **Vertical slices in one project**: less ceremony, but layer boundaries become conventions
  only, and the structure is harder to explain in a demo.
- **Single project with folders**: fastest to start; nothing prevents domain logic from leaking
  into endpoints or EF code.

## Consequences

- Positive: visible boundaries, framework-free domain tests, easy to explain with one diagram.
- Negative: more projects and mapping code (entities ↔ DTOs ↔ agent contracts).
- Enforcement: `tests/ReqMapper.ArchitectureTests/DependencyRuleTests.cs` (allow-list per
  assembly), plus code review.
