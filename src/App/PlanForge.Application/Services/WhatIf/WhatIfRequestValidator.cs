using PlanForge.Application.Models.WhatIf;
using PlanForge.Domain.Results;

namespace PlanForge.Application.Services.WhatIf;

/// <summary>Checks the shape of What-If input at the boundary: the message length, and the number and fields of the changes. The rules about the plan are the checker's.</summary>
public static class WhatIfRequestValidator
{
    public static Result<string> ValidateMessage(string? message)
    {
        string trimmed = message?.Trim() ?? string.Empty;

        if (trimmed.Length == 0)
        {
            return Result.Failure<string>(WhatIfErrors.MessageRequired);
        }

        return trimmed.Length > WhatIfLimits.MaxMessageLength
            ? Result.Failure<string>(WhatIfErrors.MessageTooLong)
            : Result.Success(trimmed);
    }

    public static Result<IReadOnlyList<WhatIfChangeRequest>> ValidateChanges(IReadOnlyList<WhatIfChangeRequest?>? changes)
    {
        if (changes is null || changes.Count == 0)
        {
            return Result.Failure<IReadOnlyList<WhatIfChangeRequest>>(WhatIfErrors.ChangesRequired);
        }

        if (changes.Count > WhatIfLimits.MaxChanges)
        {
            return Result.Failure<IReadOnlyList<WhatIfChangeRequest>>(WhatIfErrors.TooManyChanges);
        }

        List<WhatIfChangeRequest> valid = [];
        foreach (WhatIfChangeRequest? change in changes)
        {
            if (change is null || !IsWellFormed(change))
            {
                return Result.Failure<IReadOnlyList<WhatIfChangeRequest>>(WhatIfErrors.ChangeInvalid);
            }

            if (change.Kind == WhatIfChangeKinds.Leave && (change.LeaveWeeks is null) == (change.LeaveHours is null))
            {
                return Result.Failure<IReadOnlyList<WhatIfChangeRequest>>(WhatIfErrors.LeaveNeedsWeeksOrHours);
            }

            valid.Add(change);
        }

        return Result.Success<IReadOnlyList<WhatIfChangeRequest>>(valid);
    }

    private static bool IsWithin(decimal? value, decimal maximum) => value is null || value is >= 0m && value <= maximum;

    private static bool IsWellFormed(WhatIfChangeRequest change) =>
        WhatIfChangeKinds.All.Contains(change.Kind)
        && IsWithin(change.LeaveWeeks, WhatIfLimits.MaxLeaveWeeks)
        && IsWithin(change.LeaveHours, WhatIfLimits.MaxLeaveHours)
        && IsWithin(change.WeeklyHours, WhatIfLimits.MaxWeeklyHours)
        && (change.PlaceholderLabel?.Length ?? 0) <= WhatIfLimits.MaxPlaceholderLabelLength
        && (change.MentionedName?.Length ?? 0) <= WhatIfLimits.MaxMentionLength
        && (change.TaskMention?.Length ?? 0) <= WhatIfLimits.MaxMentionLength
        && (change.PlaceholderSkills?.Count ?? 0) <= WhatIfLimits.MaxPlaceholderSkills
        && (change.PlaceholderSkills ?? []).All(skill => skill is not null && (skill.SkillName?.Length ?? 0) <= WhatIfLimits.MaxSkillNameLength);
}
