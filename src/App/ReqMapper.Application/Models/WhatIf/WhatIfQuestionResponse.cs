namespace ReqMapper.Application.Models.WhatIf;

/// <summary>A question the user must answer before the change at <paramref name="ChangeIndex"/> can be checked: which person was meant.</summary>
public sealed record WhatIfQuestionResponse(int ChangeIndex, string MentionedName, IReadOnlyList<WhatIfQuestionOptionResponse> Options);

/// <summary>One person the name could mean. <paramref name="OnPlan"/> is false for a pool member the plan does not use yet.</summary>
public sealed record WhatIfQuestionOptionResponse(Guid MemberId, string Name, decimal WeeklyHours, IReadOnlyList<string> Skills, bool OnPlan);
