---
paths:
  - "tests/**"
  - "src/web/**/*.spec.ts"
---

# Testing standard

Every change ships with tests in the same change. Tests are documentation: a newcomer should
understand a feature's behaviour from its test names alone.

## Backend (xUnit v3, Shouldly, NSubstitute)

- One test project per source project: `tests/<Project>.Tests`, folders mirror the source.
  API tests live in `tests/PlanForge.Api.IntegrationTests` (WebApplicationFactory).
- Test class per unit under test: `<ClassName>Tests`. Test names describe behaviour in plain
  words: `Assign_fails_when_engineer_has_no_remaining_capacity`.
- Arrange / Act / Assert, separated by blank lines. One behaviour per test; several asserts are
  fine when they describe one outcome.
- Assertions with Shouldly (`result.ShouldBe(...)`). Do not use FluentAssertions (its licence
  changed).
- Mock only ports (interfaces at architecture boundaries) with NSubstitute. Never mock the class
  under test, value objects, or the domain. Prefer real domain objects built by small
  `...Builder`/factory helpers in a `TestData/` folder.
- No real network, no real LLM, no shared mutable state, no `Thread.Sleep`, no dependence on
  test order or the current time (inject `TimeProvider`; use `FakeTimeProvider`).
- Database tests use PostgreSQL through the `tests/PlanForge.Testing.Database` library. Each
  database test class gets its own throwaway `planforge_test_<random>` database on the local
  server (`PLANFORGE_TEST_POSTGRES` when set, otherwise the compose server), dropped afterwards.
  `MigrateAsync` runs once per class, and each test gets a fresh owner.
- Document tests build PDF, Word and PowerPoint fixtures with the
  `tests/PlanForge.Testing.Documents` library, shared by `PlanForge.Infrastructure.Tests` and
  `PlanForge.Api.IntegrationTests`.
- Only `PlanForge.Infrastructure.Tests` database classes and `PlanForge.Api.IntegrationTests` need
  PostgreSQL; unit tests never connect. If the server is down, database tests fail with the
  "Start PostgreSQL: docker compose up -d --wait" message. They are never skipped, and
  Testcontainers is not used.
- Use `TestContext.Current.CancellationToken` for async calls.

## What must be tested

- Domain rules and invariants: every rule, including boundaries (exactly at capacity, zero,
  negative).
- Use cases: success path, each validation failure, each business failure.
- Deterministic agent tools: exhaustively; these protect the "no hallucinated capacity" promise.
- Endpoints: status codes and response shapes, including ProblemDetails for failures.
- Architecture rules: update `PlanForge.ArchitectureTests` when a new project or rule appears.

## Frontend (Vitest via `ng test`)

- `.spec.ts` next to every component, store, service and pipe.
- Test behaviour through the DOM for components (what the user sees and does), and through
  public signals/methods for stores. Do not test private members.
- Mock HTTP with `provideHttpClientTesting()` + `HttpTestingController`; never real calls.
- Use `fixture.whenStable()` with signals; no arbitrary timeouts.

## Never

- Skip, comment out, or weaken a failing test to make the build green. Fix the code, or if the
  test is wrong, fix the test and explain why in the commit message.
- Assert on implementation details (private methods, call counts on non-port collaborators).
