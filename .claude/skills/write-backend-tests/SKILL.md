---
name: write-backend-tests
description: Test-engineer skill for ReqMapper .NET tests - finding untested behaviours from the acceptance criteria and code, then writing xUnit v3 unit, integration (WebApplicationFactory, throwaway PostgreSQL databases) and architecture tests with Shouldly and NSubstitute, named as specifications. Changes tests only.
context: fork
agent: test-engineer
---

# Write backend tests

## Task

$ARGUMENTS

(If no task is given above, apply this skill to the task in your brief.)

## 1. Find the gaps

1. List the behaviours from the acceptance criteria and the plan's test section.
2. Read the changed code: every branch, guard, `Result` failure and invariant is a behaviour.
3. Read existing tests; mark each behaviour covered / missing. Only write the missing ones.

## 2. Where tests go

| Code | Project | Style |
|---|---|---|
| Domain | `ReqMapper.Domain.Tests` | pure unit, real objects |
| Application | `ReqMapper.Application.Tests` | unit, ports substituted |
| Infrastructure | `ReqMapper.Infrastructure.Tests` | database classes: real EF on local PostgreSQL; other classes: unit |
| Api | `ReqMapper.Api.IntegrationTests` | `WebApplicationFactory<Program>` on local PostgreSQL |
| Agents | `ReqMapper.Agents.Tests` | see `test-agents-with-fake-llm` |
| Layer rules | `ReqMapper.ArchitectureTests` | NetArchTest / assembly references |

Create a missing project with the same csproj shape as existing test projects, add it to
`ReqMapper.slnx`.

## 3. How to write them

```csharp
public sealed class AddTeamMemberHandlerTests
{
    [Fact]
    public async Task Rejects_a_member_with_negative_weekly_hours()
    {
        var repository = Substitute.For<IResourcePoolRepository>();
        var handler = new AddTeamMemberHandler(repository);

        Result<TeamMemberResponse> result = await handler.HandleAsync(
            TeamMemberCommands.Valid() with { WeeklyHours = -1 }, TestContext.Current.CancellationToken);

        result.Error.Type.ShouldBe(ErrorType.Validation);
        await repository.DidNotReceiveWithAnyArgs().AddAsync(default!, default);
    }
}
```

- Names state the rule in plain words; Arrange / Act / Assert separated by blank lines.
- Boundaries for every numeric rule: below, at, above.
- `[Theory]` with readable `TheoryData` for rule tables.
- Integration tests: assert status code, JSON shape and ProblemDetails for failures; replace
  the LLM and external services in `ConfigureTestServices`.
- Test data via builders (`create-test-data-builders`), never long inline object setup.

## 4. Tests that need PostgreSQL

Start the server first: `docker compose up -d --wait`. Only two places need it:
`ReqMapper.Infrastructure.Tests` (its database classes) and `ReqMapper.Api.IntegrationTests`
(every class, because host start runs `DatabaseInitializer`). Domain, Application,
Agents.Abstractions, Agents and Architecture tests, and every other Infrastructure test, are unit
tests and never connect.

Use `tests/ReqMapper.Testing.Database` (`TestPostgresServer`, `TestDatabase`):

- One throwaway, empty database per test class (`reqmapper_test_<random>`), created at the start
  and dropped at the end. Infrastructure fixtures call `MigrateAsync` once per class; in Api
  tests the app's own `DatabaseInitializer` migrates, with `Persistence:ConnectionString` pointed
  at the test database.
- Each test creates its data under a fresh owner (`UserId`); no cleanup between tests.
- A test of `DatabaseInitializer` creates its own `TestDatabase` per case.
- Never `EnsureCreated` (tests must exercise the real migrations). Never skip, filter out or
  weaken a database test; a stopped server must fail them all with the one clear message.
- Server: `REQMAPPER_TEST_POSTGRES` when set, otherwise the dev compose server.

## 5. Rules

- Change tests and test helpers only. If a test exposes a production bug, leave it failing and
  report it (test name, expected, actual) to the scrum-master.
- No real network/LLM, no `Thread.Sleep`, no current time (use `FakeTimeProvider`), no shared
  mutable state.

Report: tests added (names), gaps intentionally not covered, bugs found, results.
