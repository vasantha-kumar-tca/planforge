namespace PlanForge.Application.Models.WhatIf;

/// <summary>What the changes do to the plan: assigned hours that move per person, and tasks that lose their person.</summary>
public sealed record WhatIfImpactResponse(
    IReadOnlyList<WhatIfMemberHoursResponse> MemberHours,
    IReadOnlyList<WhatIfUnassignedTaskResponse> NewlyUnassignedTasks);
