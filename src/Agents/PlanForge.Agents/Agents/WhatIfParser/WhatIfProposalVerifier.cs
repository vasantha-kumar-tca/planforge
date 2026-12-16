using PlanForge.Agents.Abstractions.WhatIf;

namespace PlanForge.Agents.Agents.WhatIfParser;

/// <summary>
/// The C# check of what the model proposed (ADR 0014, Verifier). Unlike a list of independent suggestions, a
/// What-If answer is one reading of one sentence, so a single broken rule rejects the whole answer
/// (<see langword="null"/> is returned) and nothing from it is used:
/// <list type="bullet">
/// <item>the kind is one the library knows, and there are at most <c>maxChanges</c> changes;</item>
/// <item>hours are 0 to 168 a week, leave weeks are 0 to 52, leave hours are 0 to 168 times 52;</item>
/// <item>names and mentions are at most 100 characters, a label and a skill name at most 60, at most 30 skills;</item>
/// <item>a task ID is one of the request's IDs, or absent;</item>
/// <item><c>addPerson</c> names an existing person or describes a new one, never both; only <c>addPerson</c> carries a new person;</item>
/// <item>seniority is junior, mid or senior; proficiency is 1 to 5.</item>
/// </list>
/// A null element inside the model's list is unusable output and rejects the answer too.
/// </summary>
internal static class WhatIfProposalVerifier
{
    // Keep equal to WhatIfLimits in PlanForge.Application, which bounds the same fields on /check and /apply.
    private const decimal MaxWeeklyHours = 168m;
    private const decimal MaxLeaveWeeks = 52m;
    private const decimal MaxLeaveHours = MaxWeeklyHours * MaxLeaveWeeks;
    private const int MaxNameLength = 100;
    private const int MaxLabelLength = 60;
    private const int MaxSkills = 30;
    private const int MinProficiency = 1;
    private const int MaxProficiency = 5;

    private static readonly HashSet<string> _kinds = new(StringComparer.Ordinal)
    {
        "leave", "weeklyCapacity", "addPerson", "removePerson", "pin", "unpin",
    };

    private static readonly HashSet<string> _seniorities = new(StringComparer.Ordinal) { "junior", "mid", "senior" };

    public static WhatIfParse? Verify(WhatIfProposal proposal, IReadOnlyList<WhatIfTaskRef> tasks, int maxChanges)
    {
        ArgumentNullException.ThrowIfNull(proposal);
        ArgumentNullException.ThrowIfNull(tasks);

        if (proposal.Changes.Count > maxChanges || proposal.Changes.Any(change => change is null))
        {
            return null;
        }

        HashSet<string> taskIds = [.. tasks.Select(task => task.TaskId)];
        List<ParsedWhatIfChange> verified = [];

        foreach (WhatIfProposalChange change in proposal.Changes)
        {
            if (VerifyChange(change, taskIds) is not { } parsed)
            {
                return null;
            }

            verified.Add(parsed);
        }

        return new WhatIfParse(WhatIfParseOutcome.Completed, verified, proposal.Unrecognised);
    }

    private static ParsedWhatIfChange? VerifyChange(WhatIfProposalChange change, HashSet<string> taskIds)
    {
        if (change.Kind is not { } kind || !_kinds.Contains(kind))
        {
            return null;
        }

        bool valid = IsWithin(change.LeaveWeeks, MaxLeaveWeeks)
            && IsWithin(change.LeaveHours, MaxLeaveHours)
            && IsWithin(change.WeeklyHours, MaxWeeklyHours)
            && IsShort(change.PersonName, MaxNameLength)
            && IsShort(change.TaskMention, MaxNameLength)
            && (change.TaskId is null || taskIds.Contains(change.TaskId))
            && IsValidNewPerson(change);

        return valid
            ? new ParsedWhatIfChange(
                kind,
                change.PersonName,
                change.LeaveWeeks,
                change.LeaveHours,
                change.WeeklyHours,
                change.TaskId,
                change.TaskMention,
                ToParsed(change.NewPerson))
            : null;
    }

    private static bool IsValidNewPerson(WhatIfProposalChange change)
    {
        bool hasName = !string.IsNullOrWhiteSpace(change.PersonName);

        if (change.Kind == "addPerson" && hasName == (change.NewPerson is not null))
        {
            return false;
        }

        if (change.NewPerson is null)
        {
            return true;
        }

        WhatIfProposalNewPerson person = change.NewPerson;
        return change.Kind == "addPerson"
            && person.Label is not null
            && person.Label.Length <= MaxLabelLength
            && person.Skills is not null
            && person.Skills.Count <= MaxSkills
            && person.Skills.All(IsValidSkill);
    }

    private static bool IsValidSkill(WhatIfProposalSkill? skill) =>
        skill?.Skill is { } name
        && name.Length <= MaxLabelLength
        && (skill.Seniority is null || _seniorities.Contains(skill.Seniority))
        && (skill.Proficiency is null || skill.Proficiency is >= MinProficiency and <= MaxProficiency);

    private static bool IsWithin(decimal? value, decimal maximum) => value is null || (value >= 0m && value <= maximum);

    private static bool IsShort(string? text, int maxLength) => text is null || text.Length <= maxLength;

    private static ParsedNewPerson? ToParsed(WhatIfProposalNewPerson? person) =>
        person is null
            ? null
            : new ParsedNewPerson(person.Label, [.. person.Skills.Select(skill => new ParsedSkill(skill.Skill, skill.Seniority, skill.Proficiency))]);
}
