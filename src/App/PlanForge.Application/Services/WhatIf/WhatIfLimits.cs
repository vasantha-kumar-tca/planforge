using PlanForge.Agents.Abstractions.WhatIf;

namespace PlanForge.Application.Services.WhatIf;

/// <summary>The input limits of the What-If requests.</summary>
public static class WhatIfLimits
{
    public const int MaxMessageLength = 500;
    public const int MaxChanges = WhatIfParseLimits.MaxChanges;
    public const int MaxPlaceholderLabelLength = 60;
    public const int MaxPlaceholderSkills = 30;
    public const int MaxSkillNameLength = 60;
    public const int MaxMentionLength = 200;

    // The same bounds as WhatIfProposalVerifier in the agents library (MaxWeeklyHours, MaxLeaveWeeks, MaxLeaveHours). The
    // library cannot be referenced from here, so keep the two sets equal. They bound what a client may send to /check and /apply.
    public const decimal MaxWeeklyHours = 168m;
    public const decimal MaxLeaveWeeks = 52m;
    public const decimal MaxLeaveHours = MaxWeeklyHours * MaxLeaveWeeks;
}
