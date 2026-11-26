---
name: add-domain-model
description: Backend-dev recipe for adding or changing ReqMapper domain types in ReqMapper.Domain - entities with identity, value objects, enums, invariants enforced in constructors and methods, domain errors, and exhaustive unit tests. Pure C#, no frameworks.
context: fork
agent: backend-dev
---

# Add a domain model

## Task

$ARGUMENTS

(If no task is given above, apply this skill to the task in your brief.)

Example: `TeamMember` with skills and weekly capacity. Location:
`src/App/ReqMapper.Domain/<Feature>/` (e.g. `ResourcePool/`).

## Entities (have identity and a lifecycle)

```csharp
public sealed class TeamMember
{
    private readonly List<Skill> _skills = [];

    private TeamMember(TeamMemberId id, PersonName name, WeeklyCapacity capacity) { ... }

    public TeamMemberId Id { get; }
    public PersonName Name { get; private set; }
    public WeeklyCapacity Capacity { get; private set; }
    public IReadOnlyList<Skill> Skills => _skills;

    public static Result<TeamMember> Create(PersonName name, WeeklyCapacity capacity) { ... }
    public Result AddSkill(Skill skill) { ... }        // rule: no duplicate technology
    public Result ChangeCapacity(WeeklyCapacity capacity) { ... }
}
```

- Private setters and a factory (`Create`) or constructor that enforces invariants. State only
  changes through intention-revealing methods; no public setters.
- Collections are private `List<T>` exposed as `IReadOnlyList<T>`.
- A private parameterless constructor for EF Core is allowed, with a one-line comment.

## Value objects (defined by their values)

- `readonly record struct` or `sealed record` with validation in a factory:
  `WeeklyCapacity.Create(int hours)` rejects negatives and values above the configured maximum.
- Strongly typed IDs: `readonly record struct TeamMemberId(Guid Value)` with `New()`.
- Enums for closed sets (`Proficiency { Junior, Mid, Senior }`).

## Rules and errors

- Expected rule violations return `Result` with a named domain error
  (`ResourcePoolErrors.DuplicateSkill`), defined as static members in one `<Feature>Errors` class.
- Throw only for programmer errors (null arguments).
- No EF attributes, DI, logging, async or I/O in Domain. No `DateTime.Now`: pass time in.

## Tests: `tests/ReqMapper.Domain.Tests/<Feature>/<Type>Tests.cs`

Every invariant, including boundaries (0, the maximum, the maximum + 1, duplicates, empty).
Create the test project if missing (copy an existing test csproj shape; reference only
ReqMapper.Domain; add it to `ReqMapper.slnx`).

## Verify

`dotnet build ReqMapper.slnx` and `dotnet test --solution ReqMapper.slnx` green.
