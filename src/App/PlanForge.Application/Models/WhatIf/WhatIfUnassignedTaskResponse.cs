using PlanForge.Agents.Abstractions.Planning;

namespace PlanForge.Application.Models.WhatIf;

/// <summary>A task that was assigned before the changes and is not now, with the allocator's reason.</summary>
public sealed record WhatIfUnassignedTaskResponse(string TaskId, string Title, UnassignedReason Reason);
