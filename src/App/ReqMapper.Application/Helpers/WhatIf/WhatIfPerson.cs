namespace ReqMapper.Application.Helpers.WhatIf;

/// <summary>
/// A person a What-If message can name: a member of the plan, a placeholder, or a pool member the plan does not use yet.
/// <paramref name="Skills"/> are display names, for the questions the user answers.
/// </summary>
public sealed record WhatIfPerson(Guid Id, string Name, decimal WeeklyHours, IReadOnlyList<string> Skills, bool OnPlan, bool IsPlaceholder);
