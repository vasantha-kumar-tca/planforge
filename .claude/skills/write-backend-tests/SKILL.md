---
name: write-backend-tests
description: Test-engineer skill for ReqMapper .NET tests - finding untested behaviours from the acceptance criteria and code, then writing xUnit v3 unit, integration (WebApplicationFactory, in-memory SQLite) and architecture tests with Shouldly and NSubstitute, named as specifications. Changes tests only.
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
| Infrastructure | `ReqMapper.Infrastructure.Tests` | in-memory SQLite, real EF |
| Api | `ReqMapper.Api.IntegrationTests` | `WebApplicationFactory<Program>` |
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

## 4. Rules

- Change tests and test helpers only. If a test exposes a production bug, leave it failing and
  report it (test name, expected, actual) to the scrum-master.
- No real network/LLM, no `Thread.Sleep`, no current time (use `FakeTimeProvider`), no shared
  mutable state.

Report: tests added (names), gaps intentionally not covered, bugs found, results.
