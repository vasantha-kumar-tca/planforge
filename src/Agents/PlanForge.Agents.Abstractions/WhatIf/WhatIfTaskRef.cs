namespace PlanForge.Agents.Abstractions.WhatIf;

/// <summary>A task the message may refer to.</summary>
/// <param name="TaskId">The ID the plan gave the task, for example <c>T14</c>.</param>
/// <param name="Title">The task title.</param>
public sealed record WhatIfTaskRef(string TaskId, string Title);
