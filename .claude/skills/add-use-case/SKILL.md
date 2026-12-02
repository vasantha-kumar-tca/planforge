---
name: add-use-case
description: Backend-dev recipe for a ReqMapper.Application use case - request record, response DTO, validator, handler returning Result, ports, mapping, DI registration, unit tests.
context: fork
agent: backend-dev
---

# Add a use case

## Task

$ARGUMENTS

Layout (ADR 0038), e.g. feature `ResourcePool`, flat per category:

- `src/App/ReqMapper.Application/Services/ResourcePool/`: handler, validator.
- `src/App/ReqMapper.Application/Models/ResourcePool/`: command, response, `*Mappings`.
- `Helpers/<Feature>/`: non-use-case logic only, named for what it does (never `*Helper`).

## Files

| File | Content |
|---|---|
| `AddTeamMemberCommand.cs` | `public sealed record AddTeamMemberCommand(string Name, int WeeklyHours, IReadOnlyList<SkillInput> Skills);` |
| `AddTeamMemberValidator.cs` | `internal sealed`; returns `Result` with field-level errors (required, lengths, ranges, known enums) |
| `TeamMemberResponse.cs` | response record; only what callers need, never a domain entity |
| `AddTeamMemberHandler.cs` | `public sealed class` with `Task<Result<TeamMemberResponse>> HandleAsync(AddTeamMemberCommand command, CancellationToken cancellationToken)` |

## Handler shape

1. Validate input (validator). Return its errors as `Result` failure.
2. Load what is needed through **ports** (`ITeamMemberRepository`), declared in
   `ReqMapper.Application.Contracts` (`Repositories/<Feature>/` for database ports, `Services/<Feature>/`
   for other outbound ports) with the minimum members. Write usings in full.
3. Create or change domain objects through their methods; propagate domain `Result` errors.
4. Persist through the port; map to the response DTO.

Keep handlers short and linear. Extract a private method or a small collaborator when a step
grows, never a "helper" class.

## Shared building blocks (create once)

- `Result`, `Result<T>`, `ResultError` (code, message, `ErrorType`: Validation | NotFound |
  Conflict | Failure, optional target) live in `src/App/ReqMapper.Domain/Results/` (namespace
  `ReqMapper.Domain.Results`), so Domain and Application both use them. Add
  `using ReqMapper.Domain.Results;` where needed. The Api maps `ResultError.Type` to HTTP status
  codes. Create results with the factories on the non-generic `Result`: `Result.Success()`,
  `Result.Success<T>(value)`, `Result.Failure(error)` and `Result.Failure<T>(error)` (each also
  takes a list of errors). `Result<T>` has no public factories.
- Mapping lives in static `<Feature>Mappings` extension methods (`ToResponse()`), or, for agents,
  `ToAgentContract()` methods in Infrastructure adapters. No mapping library.

## Agents

A use case that runs agents calls the agents library only through its facade/contracts from
`ReqMapper.Agents.Abstractions` (e.g. `IPlanningWorkflow`), never agent classes directly.

## Registration and tests

- Register the handler (scoped) in `Application/DependencyInjection.cs`. A handler an Infrastructure
  hosted worker calls gets a one-method `I*Handler` port in `Contracts/Handlers/<Feature>/`; its command
  goes in `Contracts/Models/<Feature>/`; register `AddScoped<IXHandler, XHandler>()`.
- `tests/ReqMapper.Application.Tests/Services/<Feature>/<UseCase>HandlerTests.cs`: success, each
  validation error, each domain/business failure, port interactions that matter (with
  NSubstitute). Create the project if missing.

## Verify

Build and tests green.
