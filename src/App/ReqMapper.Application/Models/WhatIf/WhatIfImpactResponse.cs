using ReqMapper.Agents.Abstractions.Planning;

namespace ReqMapper.Application.Models.WhatIf;

/// <summary>What the changes do to the plan: assigned hours that move per person, and tasks that lose their person.</summary>
public sealed record WhatIfImpactResponse(
    IReadOnlyList<WhatIfMemberHoursResponse> MemberHours,
    IReadOnlyList<WhatIfUnassignedTaskResponse> NewlyUnassignedTasks);

/// <summary>A person whose assigned hours change; <paramref name="ToHours"/> is 0 for a removed person.</summary>
public sealed record WhatIfMemberHoursResponse(Guid MemberId, string? MemberName, bool IsPlaceholder, decimal FromHours, decimal ToHours);

/// <summary>A task that was assigned before the changes and is not now, with the allocator's reason.</summary>
public sealed record WhatIfUnassignedTaskResponse(string TaskId, string Title, UnassignedReason Reason);
