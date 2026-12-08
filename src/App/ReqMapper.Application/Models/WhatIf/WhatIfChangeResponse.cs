namespace ReqMapper.Application.Models.WhatIf;

/// <summary>
/// One change of a preview with what the checks decided. <paramref name="Request"/> is what to send back to check or
/// apply it (with the chosen person filled in). <paramref name="MentionedName"/> and <paramref name="TaskMention"/> are the
/// words the user wrote, kept so a change that could not be resolved can say what was not found.
/// <paramref name="RejectionReason"/> is a <see cref="WhatIfRejectionReason"/> name, set when the status is rejected.
/// </summary>
public sealed record WhatIfChangeResponse(
    int Index,
    string Kind,
    string Status,
    WhatIfChangeRequest Request,
    Guid? MemberId,
    string? MemberName,
    string? MentionedName,
    string? TaskId,
    string? TaskTitle,
    string? TaskMention,
    decimal? LeaveWeeks,
    decimal? LeaveHours,
    decimal? FromWeeklyHours,
    decimal? ToWeeklyHours,
    string? PlaceholderLabel,
    IReadOnlyList<WhatIfPlaceholderSkillRequest>? PlaceholderSkills,
    string? RejectionReason);
