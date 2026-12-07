---
name: create-test-data-builders
description: Use when adding C# test builders, object mothers, team fixtures or sample requirements documents.
---

# Create test data builders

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

## Rules

Realistic, diverse names and skills; no real people's personal data. Keep builders free of
assertions and logic beyond construction.
