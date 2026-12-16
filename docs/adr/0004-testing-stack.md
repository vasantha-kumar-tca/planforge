# 0004. Testing stack

- **Status**: Accepted
- **Date**: 2026-11-26

## Context

Every change ships with tests (not strictly test-first). Tests double as documentation for
people exploring the code, so they must read clearly.

## Decision

- Backend: **xUnit v3** running on the **Microsoft Testing Platform** (selected in
  `global.json`; recent SDKs no longer run these projects through VSTest), **Shouldly** for
  assertions, **NSubstitute** for substituting ports, **NetArchTest** for architecture rules,
  `WebApplicationFactory` for API integration tests.
- Frontend: **Vitest** through Angular's `ng test` builder (the Angular default).
- No end-to-end browser tests for now.

## Alternatives considered

- **FluentAssertions**: its licence became commercial from version 8; Shouldly is MIT and reads
  similarly.
- **Moq**: NSubstitute's syntax is shorter and reads better in demos.
- **Karma/Jasmine or Jest**: Karma is deprecated; Vitest is Angular's default runner.
- **Playwright E2E**: valuable later for the demo scenarios; out of scope for now.

## Consequences

- Positive: fast, readable tests; one command per side (`dotnet test --solution PlanForge.slnx`,
  `npm run test:ci`).
- Negative: no automated browser-level coverage of the demo flows.
- Enforcement: `.claude/rules/testing.md`, the Stop hook, the definition of done.
