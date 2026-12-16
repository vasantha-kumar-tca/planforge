using PlanForge.Agents.Abstractions.WhatIf;
using PlanForge.Application.Contracts.Models.Plans;
using PlanForge.Application.Models.WhatIf;

namespace PlanForge.Application.Helpers.WhatIf;

/// <summary>
/// Turns what the parser read into requests the checks understand: names become people (or an unknown name, or a question),
/// task words become a task of the plan, seniority becomes a proficiency. The parser never sees IDs; every ID here
/// comes from the plan or the pool.
/// </summary>
public static class WhatIfParseMapper
{
    private const string AddPersonKind = "addPerson";

    public static WhatIfProposedChange Map(ParsedWhatIfChange parsed, WhatIfPeople people, PlanContent content)
    {
        ArgumentNullException.ThrowIfNull(parsed);
        ArgumentNullException.ThrowIfNull(people);
        ArgumentNullException.ThrowIfNull(content);

        return CarryMentions(MapKind(parsed, people, content));
    }

    /// <summary>
    /// Rebuilds the change a client sends back to check or apply. IDs are used as sent; a name that was not answered yet is
    /// resolved again with the same rules as in <see cref="Map"/>, so an open question stays a question and an unknown name
    /// stays an unknown name.
    /// </summary>
    public static WhatIfProposedChange Restore(WhatIfChangeRequest request, WhatIfPeople people)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(people);

        WhatIfProposedChange change = new(request, request.MentionedName, request.TaskMention, null, []);
        bool namesSomeone = request.MemberId is null && !string.IsNullOrWhiteSpace(request.MentionedName) && NeedsPerson(request);

        return namesSomeone ? WithPerson(change, request.MentionedName, people) : change;
    }

    private static bool NeedsPerson(WhatIfChangeRequest request) => request.Kind switch
    {
        WhatIfChangeKinds.Leave or WhatIfChangeKinds.WeeklyCapacity or WhatIfChangeKinds.AddMember or WhatIfChangeKinds.RemoveMember => true,
        WhatIfChangeKinds.Pin => request.TaskId is not null,
        _ => false,
    };

    private static WhatIfProposedChange CarryMentions(WhatIfProposedChange change) =>
        change with { Request = change.Request with { MentionedName = change.MentionedName, TaskMention = change.TaskMention } };

    private static WhatIfProposedChange MapKind(ParsedWhatIfChange parsed, WhatIfPeople people, PlanContent content)
    {
        if (parsed.Kind == AddPersonKind && parsed.NewPerson is not null)
        {
            return Placeholder(parsed);
        }

        string kind = KindOf(parsed.Kind);
        WhatIfChangeRequest request = new(kind, null, parsed.LeaveWeeks, parsed.LeaveHours, parsed.WeeklyHours, null, null, null);
        bool needsTask = kind is WhatIfChangeKinds.Pin or WhatIfChangeKinds.Unpin;

        WhatIfProposedChange task = needsTask ? WithTask(request, parsed, content) : WhatIfProposedChange.Of(request);
        if (task.Unresolved is not null)
        {
            return task with { MentionedName = parsed.PersonName };
        }

        if (kind == WhatIfChangeKinds.Unpin)
        {
            return task;
        }

        return WithPerson(task, parsed.PersonName, people);
    }

    private static string KindOf(string parserKind) => parserKind switch
    {
        "leave" => WhatIfChangeKinds.Leave,
        "weeklyCapacity" => WhatIfChangeKinds.WeeklyCapacity,
        AddPersonKind => WhatIfChangeKinds.AddMember,
        "removePerson" => WhatIfChangeKinds.RemoveMember,
        "pin" => WhatIfChangeKinds.Pin,
        "unpin" => WhatIfChangeKinds.Unpin,
        _ => throw new ArgumentOutOfRangeException(nameof(parserKind), parserKind, "The parser verifier lets only known kinds through."),
    };

    private static WhatIfProposedChange Placeholder(ParsedWhatIfChange parsed)
    {
        ParsedNewPerson person = parsed.NewPerson ?? throw new ArgumentException("A placeholder needs a new person.", nameof(parsed));
        WhatIfChangeRequest request = new(
            WhatIfChangeKinds.AddPlaceholder,
            null,
            null,
            null,
            parsed.WeeklyHours,
            null,
            person.Label,
            [.. person.Skills.Select(skill => new WhatIfPlaceholderSkillRequest(skill.Skill, skill.Proficiency ?? WhatIfSeniority.ProficiencyOf(skill.Seniority)))]);

        return WhatIfProposedChange.Of(request);
    }

    private static WhatIfProposedChange WithTask(WhatIfChangeRequest request, ParsedWhatIfChange parsed, PlanContent content)
    {
        bool known = parsed.TaskId is not null && content.Tasks.Any(task => task.TaskId == parsed.TaskId);

        return known
            ? new WhatIfProposedChange(request with { TaskId = parsed.TaskId }, null, parsed.TaskMention, null, [])
            : new WhatIfProposedChange(request, null, parsed.TaskMention, WhatIfRejectionReason.UnknownTask, []);
    }

    private static WhatIfProposedChange WithPerson(WhatIfProposedChange change, string? name, WhatIfPeople people)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return change with { Unresolved = WhatIfRejectionReason.MissingDetail };
        }

        IReadOnlyList<WhatIfPerson> matches = WhatIfPersonResolver.Resolve(name, people);

        return matches.Count switch
        {
            0 => change with { MentionedName = name, Unresolved = WhatIfRejectionReason.UnknownPerson },
            1 => change with { MentionedName = name, Request = change.Request with { MemberId = matches[0].Id } },
            _ => change with { MentionedName = name, Candidates = matches },
        };
    }
}
