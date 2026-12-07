---
name: write-backend-tests
description: Use when writing .NET tests beyond a trivial case (find untested behaviour; xUnit v3 unit, integration, architecture tests).
---

# Write backend tests

## 1. Find the gaps

1. List the behaviours from the acceptance criteria and the plan's test section.
2. Read the changed code: every branch, guard, `Result` failure and invariant is a behaviour.
3. Read existing tests; mark each behaviour covered / missing. Only write the missing ones.

## 2. Where tests go

| Code | Project | Style |
|---|---|---|
| Domain | `ReqMapper.Domain.Tests` | pure unit, real objects |
| Application.Contracts | `ReqMapper.Application.Contracts.Tests` | pure unit (e.g. `ChunkingSettingsTests`) |
| Application | `ReqMapper.Application.Tests` | unit, ports substituted; mirrors `Services/<Feature>/` and `Helpers/<Feature>/` |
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

Start the server first: `docker compose up -d --wait`. Only database classes in
`ReqMapper.Infrastructure.Tests` and every `ReqMapper.Api.IntegrationTests` class connect. Rules
(throwaway database per class, fresh owner per test, never `EnsureCreated`, never skip):
[reference/postgres-tests.md](reference/postgres-tests.md).

## 5. Rules

- A test that exposes a production bug: fix the code, never weaken the test. If the fix is out of
  your brief's scope, leave the test failing and report it (test name, expected, actual) under
  `Open issues:`.
- No real network/LLM, no `Thread.Sleep`, no current time (use `FakeTimeProvider`), no shared
  mutable state.

Report: tests added (names), gaps intentionally not covered, bugs found, results.
