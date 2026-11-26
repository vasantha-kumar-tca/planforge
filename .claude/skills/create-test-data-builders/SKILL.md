---
name: create-test-data-builders
description: Test-engineer recipe for ReqMapper test data - C# builders and object mothers for domain objects, DTOs and agent contracts, realistic multi-skilled team member fixtures, sample requirements documents, and TypeScript factory functions for Angular specs - so tests stay short and read like specifications.
context: fork
agent: test-engineer
---

# Create test data builders

## Task

$ARGUMENTS

(If no task is given above, apply this skill to the task in your brief.)

## C#: `tests/<Project>/TestData/`

```csharp
internal sealed class TeamMemberBuilder
{
    private string _name = "Asha Rao";
    private int _weeklyHours = 40;
    private readonly List<(string Technology, Proficiency Level)> _skills = [(".NET", Proficiency.Senior)];

    public TeamMemberBuilder Named(string name) { _name = name; return this; }
    public TeamMemberBuilder WithWeeklyHours(int hours) { _weeklyHours = hours; return this; }
    public TeamMemberBuilder WithSkill(string technology, Proficiency level) { ... }
    public TeamMember Build() => TeamMember.Create(...).Value;   // goes through domain rules
}
```

- Builders use the real domain factories, so invalid objects cannot be built by accident.
- Defaults are valid and realistic; tests override only what matters to them.
- Named scenarios (object mothers) for the demo cases:
  `SamplePools.MixedSeniorAndSpecialists()`, `SamplePools.WithoutGoSkill()`.
- One builder per type, shared within a test project. If two projects need the same data,
  duplicate small builders rather than adding a shared test-utilities project, unless the
  architect decides otherwise.

## Sample documents: `tests/ReqMapper.Agents.Tests/TestData/Documents/`

Short markdown requirement documents for the showcase scenarios (mandated Go backend;
unspecified stack; a requirement no one in the pool can do). Keep each under one page.

## TypeScript: `src/web/src/app/features/<feature>/testing/`

Factory functions with partial overrides:

```ts
export function aMember(overrides: Partial<TeamMember> = {}): TeamMember {
  return { id: 'm-1', name: 'Asha Rao', weeklyHours: 40, skills: [...], ...overrides };
}
```

Excluded from the production build by living only in spec imports.

## Rules

Realistic, diverse names and skills; no real people's personal data. Keep builders free of
assertions and logic beyond construction.
