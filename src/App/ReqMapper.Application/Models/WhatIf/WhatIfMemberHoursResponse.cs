namespace ReqMapper.Application.Models.WhatIf;

/// <summary>A person whose assigned hours change; <paramref name="ToHours"/> is 0 for a removed person.</summary>
public sealed record WhatIfMemberHoursResponse(Guid MemberId, string? MemberName, bool IsPlaceholder, decimal FromHours, decimal ToHours);
