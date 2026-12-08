using ReqMapper.Agents.Abstractions.Allocation;
using ReqMapper.Agents.Abstractions.Matching;
using ReqMapper.Application.Contracts.Models.Plans;
using ReqMapper.Application.Models.WhatIf;
using ReqMapper.Domain.Planning;
using ReqMapper.Domain.ResourcePool;

namespace ReqMapper.Application.Helpers.WhatIf;

/// <summary>
/// The per-change rules of a What-If message, in C# (the model only read the sentence): leave becomes hours at the person's
/// weekly capacity, capacity must be allowed, a person can be added once, a task must exist before it is pinned, and two
/// changes on the same person or task conflict. Pins that fail on qualification or hours are found later by the
/// dry run (<see cref="WhatIfImpactCalculator"/>), because only the allocator knows.
/// </summary>
public sealed class WhatIfChangeChecker(WeeklyCapacityPolicy capacityPolicy)
{
    private const int MinimumProficiency = 1;
    private const int MaximumProficiency = 5;

    public IReadOnlyList<WhatIfVerdict> Check(IReadOnlyList<WhatIfProposedChange> items, PlanContent content, WhatIfPeople people)
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(people);

        WhatIfVerdict?[] verdicts = new WhatIfVerdict?[items.Count];
        List<int> pinIndexes = [];
        for (int index = 0; index < items.Count; index++)
        {
            if (items[index].Request.Kind is WhatIfChangeKinds.Pin or WhatIfChangeKinds.Unpin)
            {
                pinIndexes.Add(index);
            }
            else
            {
                verdicts[index] = CheckMemberChange(items[index], content, people);
            }
        }

        // Pins are checked last: whether a person is on the plan depends on this message's additions and removals.
        MessageMembers members = MessageMembers.Of(verdicts);
        foreach (int index in pinIndexes)
        {
            verdicts[index] = CheckPin(items[index], content, people, members);
        }

        return MarkConflicts([.. verdicts.Select(verdict => verdict ?? throw new InvalidOperationException("Every change gets a verdict."))]);
    }

    private WhatIfVerdict CheckMemberChange(WhatIfProposedChange item, PlanContent content, WhatIfPeople people)
    {
        WhatIfVerdict start = new(item, item.Request, null, null);
        if (item.Unresolved is { } unresolved)
        {
            return start.Reject(unresolved);
        }

        if (item.Candidates.Count > 1 && item.Request.MemberId is null)
        {
            return start;
        }

        return item.Request.Kind switch
        {
            WhatIfChangeKinds.Leave => CheckLeave(start, content, people),
            WhatIfChangeKinds.WeeklyCapacity => CheckCapacity(start, content, people),
            WhatIfChangeKinds.AddMember => CheckAddMember(start, people),
            WhatIfChangeKinds.AddPlaceholder => CheckPlaceholder(start, content, people),
            WhatIfChangeKinds.RemoveMember => CheckRemove(start, people),
            _ => start.Reject(WhatIfRejectionReason.MissingDetail),
        };
    }

    private static WhatIfVerdict CheckLeave(WhatIfVerdict start, PlanContent content, WhatIfPeople people)
    {
        WhatIfChangeRequest request = start.Request;
        (WhatIfPerson? person, WhatIfRejectionReason? missing) = PersonOnPlan(request.MemberId, people);
        if (person is null)
        {
            return start.Reject(missing ?? WhatIfRejectionReason.MissingDetail);
        }

        bool hasWeeks = request.LeaveWeeks is > 0m;
        bool hasHours = request.LeaveHours is > 0m;
        if (hasWeeks == hasHours)
        {
            return start.Reject(WhatIfRejectionReason.MissingDetail);
        }

        MemberAvailability member = content.Pool.Members.First(candidate => candidate.MemberId.Value == person.Id);
        decimal hours = hasWeeks ? (request.LeaveWeeks ?? 0m) * member.WeeklyCapacity : request.LeaveHours ?? 0m;
        decimal total = member.LeaveHours + hours;
        if (total > member.WeeklyCapacity * content.ProjectWeeks)
        {
            return start.Reject(WhatIfRejectionReason.LeaveLongerThanProject);
        }

        return start with { Change = WhatIfChange.Leave(person.Id, hours, hasWeeks ? request.LeaveWeeks : null) };
    }

    private WhatIfVerdict CheckCapacity(WhatIfVerdict start, PlanContent content, WhatIfPeople people)
    {
        (WhatIfPerson? person, WhatIfRejectionReason? missing) = PersonOnPlan(start.Request.MemberId, people);
        if (person is null)
        {
            return start.Reject(missing ?? WhatIfRejectionReason.MissingDetail);
        }

        if (start.Request.WeeklyHours is not { } hours)
        {
            return start.Reject(WhatIfRejectionReason.MissingDetail);
        }

        if (!IsAllowedCapacity(hours))
        {
            return start.Reject(WhatIfRejectionReason.CapacityOutOfRange);
        }

        MemberAvailability member = content.Pool.Members.First(candidate => candidate.MemberId.Value == person.Id);
        return start with { Change = WhatIfChange.WeeklyCapacity(person.Id, member.WeeklyCapacity, hours) };
    }

    private static WhatIfVerdict CheckAddMember(WhatIfVerdict start, WhatIfPeople people)
    {
        WhatIfPerson? person = start.Request.MemberId is { } id ? people.Find(id) : null;

        return person switch
        {
            null => start.Reject(start.Request.MemberId is null ? WhatIfRejectionReason.MissingDetail : WhatIfRejectionReason.UnknownPerson),
            { OnPlan: true } => start.Reject(WhatIfRejectionReason.AlreadyOnPlan),
            _ => start with { Change = WhatIfChange.AddMember(person.Id, person.WeeklyHours) },
        };
    }

    private WhatIfVerdict CheckPlaceholder(WhatIfVerdict start, PlanContent content, WhatIfPeople people)
    {
        WhatIfChangeRequest request = start.Request with { MemberId = start.Request.MemberId ?? NewPlaceholderId() };
        start = start with { Request = request };
        string label = request.PlaceholderLabel?.Trim() ?? string.Empty;
        IReadOnlyList<WhatIfPlaceholderSkillRequest> skills = request.PlaceholderSkills ?? [];

        if (label.Length == 0 || request.WeeklyHours is null || skills.Count == 0 || !skills.All(IsValidSkill))
        {
            return start.Reject(WhatIfRejectionReason.MissingDetail);
        }

        if (!IsAllowedCapacity(request.WeeklyHours.Value))
        {
            return start.Reject(WhatIfRejectionReason.CapacityOutOfRange);
        }

        // The ID comes from the client, and the pool holds members that WhatIfPeople leaves out (a deleted team member), so
        // the pool itself is checked: a repeated ID would make the allocator throw.
        Guid id = request.MemberId ?? Guid.Empty;
        bool taken = people.Find(id) is not null || content.Pool.Members.Any(member => member.MemberId.Value == id);

        return taken
            ? start.Reject(WhatIfRejectionReason.AlreadyOnPlan)
            : start with { Change = WhatIfChange.AddPlaceholder(id, label, request.WeeklyHours.Value) };
    }

    private static Guid NewPlaceholderId() => Domain.ResourcePool.MemberId.New().Value;

    private static WhatIfVerdict CheckRemove(WhatIfVerdict start, WhatIfPeople people)
    {
        (WhatIfPerson? person, WhatIfRejectionReason? missing) = PersonOnPlan(start.Request.MemberId, people);

        return person is null
            ? start.Reject(missing ?? WhatIfRejectionReason.MissingDetail)
            : start with { Change = WhatIfChange.RemoveMember(person.Id) };
    }

    private static WhatIfVerdict CheckPin(WhatIfProposedChange item, PlanContent content, WhatIfPeople people, MessageMembers members)
    {
        WhatIfVerdict start = new(item, item.Request, null, null);
        if (item.Unresolved is { } unresolved)
        {
            return start.Reject(unresolved);
        }

        string? taskId = item.Request.TaskId;
        if (taskId is null || content.Tasks.All(task => task.TaskId != taskId))
        {
            return start.Reject(WhatIfRejectionReason.UnknownTask);
        }

        TaskPin? current = content.Pins.FirstOrDefault(pin => pin.TaskId == taskId);
        if (item.Request.Kind == WhatIfChangeKinds.Unpin)
        {
            return current is null
                ? start.Reject(WhatIfRejectionReason.TaskNotPinned)
                : start with { Request = item.Request with { MemberId = current.MemberId.Value }, Change = WhatIfChange.Unpin(taskId, current.MemberId.Value) };
        }

        if (item.Candidates.Count > 1 && item.Request.MemberId is null)
        {
            return start;
        }

        return CheckPinTarget(start, taskId, current, people, members);
    }

    private static WhatIfVerdict CheckPinTarget(WhatIfVerdict start, string taskId, TaskPin? current, WhatIfPeople people, MessageMembers members)
    {
        if (start.Request.MemberId is not { } memberId)
        {
            return start.Reject(WhatIfRejectionReason.MissingDetail);
        }

        if (members.Removed.Contains(memberId) || members.Placeholders.Contains(memberId))
        {
            return start.Reject(WhatIfRejectionReason.ConflictingChanges);
        }

        WhatIfPerson? person = people.Find(memberId);
        if (person is null)
        {
            return start.Reject(WhatIfRejectionReason.UnknownPerson);
        }

        if (!person.OnPlan && !members.Added.Contains(memberId))
        {
            return start.Reject(WhatIfRejectionReason.NotOnPlan);
        }

        return current?.MemberId.Value == memberId
            ? start.Reject(WhatIfRejectionReason.PinUnchanged)
            : start with { Change = WhatIfChange.Pin(taskId, memberId) };
    }

    // Two ready changes on one person (other than pins) or on one task, or a pin to a person this message removes, conflict.
    private static List<WhatIfVerdict> MarkConflicts(List<WhatIfVerdict> verdicts)
    {
        HashSet<WhatIfVerdict> conflicting = [];
        foreach (IGrouping<Guid, WhatIfVerdict> group in verdicts
            .Where(verdict => verdict.IsReady && verdict.Change is { Kind: not (WhatIfChangeKind.Pin or WhatIfChangeKind.Unpin) })
            .GroupBy(verdict => verdict.Change?.MemberId ?? Guid.Empty))
        {
            AddIfMany(group, conflicting);
        }

        foreach (IGrouping<string, WhatIfVerdict> group in verdicts
            .Where(verdict => verdict.IsReady && verdict.Change is { Kind: WhatIfChangeKind.Pin or WhatIfChangeKind.Unpin })
            .GroupBy(verdict => verdict.Change?.TaskId ?? string.Empty))
        {
            AddIfMany(group, conflicting);
        }

        // A pin to a person this message removes or creates was refused already; the removal it clashes with is refused too.
        HashSet<Guid> pinnedAway = [.. verdicts
            .Where(verdict => verdict.Reason == WhatIfRejectionReason.ConflictingChanges && verdict.Request.MemberId is not null)
            .Select(verdict => verdict.Request.MemberId ?? Guid.Empty)];
        conflicting.UnionWith(verdicts.Where(verdict => verdict.IsReady && verdict.Change is { Kind: WhatIfChangeKind.RemoveMember } removal && pinnedAway.Contains(removal.MemberId)));

        return [.. verdicts.Select(verdict => conflicting.Contains(verdict) ? verdict.Reject(WhatIfRejectionReason.ConflictingChanges) : verdict)];
    }

    private static void AddIfMany(IEnumerable<WhatIfVerdict> group, HashSet<WhatIfVerdict> conflicting)
    {
        List<WhatIfVerdict> members = [.. group];
        if (members.Count > 1)
        {
            conflicting.UnionWith(members);
        }
    }

    private static (WhatIfPerson? Person, WhatIfRejectionReason? Reason) PersonOnPlan(Guid? memberId, WhatIfPeople people)
    {
        if (memberId is not { } id)
        {
            return (null, WhatIfRejectionReason.MissingDetail);
        }

        WhatIfPerson? person = people.Find(id);

        return person switch
        {
            null => (null, WhatIfRejectionReason.UnknownPerson),
            { OnPlan: false } => (null, WhatIfRejectionReason.NotOnPlan),
            _ => (person, null),
        };
    }

    private bool IsAllowedCapacity(decimal hours) => WeeklyCapacity.Create(hours, capacityPolicy).IsSuccess;

    private static bool IsValidSkill(WhatIfPlaceholderSkillRequest skill) =>
        !string.IsNullOrWhiteSpace(skill.SkillName) && skill.Proficiency is >= MinimumProficiency and <= MaximumProficiency;

    private sealed record MessageMembers(HashSet<Guid> Added, HashSet<Guid> Removed, HashSet<Guid> Placeholders)
    {
        public static MessageMembers Of(IReadOnlyList<WhatIfVerdict?> verdicts)
        {
            static HashSet<Guid> Ids(IReadOnlyList<WhatIfVerdict?> all, WhatIfChangeKind kind) =>
                [.. all.Where(verdict => verdict?.Change?.Kind == kind).Select(verdict => verdict?.Change?.MemberId ?? Guid.Empty)];

            return new MessageMembers(
                Ids(verdicts, WhatIfChangeKind.AddMember),
                Ids(verdicts, WhatIfChangeKind.RemoveMember),
                Ids(verdicts, WhatIfChangeKind.AddPlaceholder));
        }
    }
}
