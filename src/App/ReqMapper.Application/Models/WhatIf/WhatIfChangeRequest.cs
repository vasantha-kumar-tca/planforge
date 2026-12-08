namespace ReqMapper.Application.Models.WhatIf;

/// <summary>
/// One change as the client sends it: a <see cref="WhatIfChangeKinds"/> value and only the fields that kind uses.
/// A leave has exactly one of <paramref name="LeaveWeeks"/> and <paramref name="LeaveHours"/>. A placeholder without a
/// <paramref name="MemberId"/> gets one when it is checked. <paramref name="MentionedName"/> and <paramref name="TaskMention"/>
/// are the words the user wrote, sent back as received: a check uses them to ask again about a name that is still open,
/// or to reject an unknown one, without the model.
/// </summary>
public sealed record WhatIfChangeRequest(
    string Kind,
    Guid? MemberId,
    decimal? LeaveWeeks,
    decimal? LeaveHours,
    decimal? WeeklyHours,
    string? TaskId,
    string? PlaceholderLabel,
    IReadOnlyList<WhatIfPlaceholderSkillRequest>? PlaceholderSkills,
    string? MentionedName = null,
    string? TaskMention = null);
