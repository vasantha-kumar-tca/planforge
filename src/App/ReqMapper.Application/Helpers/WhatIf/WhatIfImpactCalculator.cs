using ReqMapper.Agents.Abstractions.Allocation;
using ReqMapper.Agents.Abstractions.Planning;
using ReqMapper.Application.Contracts.Models.Plans;
using ReqMapper.Application.Helpers.Plans;
using ReqMapper.Application.Models.WhatIf;
using ReqMapper.Domain.Planning;

namespace ReqMapper.Application.Helpers.WhatIf;

/// <summary>
/// The one allocator dry run of a preview. It allocates the edited content, then says what changed: hours per person,
/// and tasks that were assigned before and are not now. A pin the allocator could not keep (the person lacks the skill
/// or the hours) is turned back into a rejection with the allocator's reason, so the user sees why (Day 5 reasons).
/// </summary>
public sealed class WhatIfImpactCalculator(IPlanAllocator allocator)
{
    private const decimal NoHours = 0m;

    public WhatIfDryRun Run(PlanContent original, PlanContent edited, IReadOnlyList<WhatIfVerdict> verdicts, WhatIfPeople people)
    {
        ArgumentNullException.ThrowIfNull(original);
        ArgumentNullException.ThrowIfNull(edited);
        ArgumentNullException.ThrowIfNull(verdicts);
        ArgumentNullException.ThrowIfNull(people);

        AllocationResult allocation = allocator.Allocate(edited.ToAllocationRequest());
        PlanContent result = edited with { Allocation = allocation };

        return new WhatIfDryRun(result, [.. verdicts.Select(verdict => RejectFailedPin(verdict, allocation))], Impact(original, result, people));
    }

    private static WhatIfVerdict RejectFailedPin(WhatIfVerdict verdict, AllocationResult allocation)
    {
        if (verdict.Change is not { Kind: WhatIfChangeKind.Pin } pin)
        {
            return verdict;
        }

        UnassignedReason? reason = allocation.Unassigned.FirstOrDefault(task => task.TaskId == pin.TaskId)?.Reason;

        return reason switch
        {
            // The allocator checks "nobody in the pool qualifies" before "the pinned member does not"; either way this person lacks the skill.
            UnassignedReason.NoQualifiedMember or UnassignedReason.PinnedMemberNotQualified => verdict.Reject(WhatIfRejectionReason.MemberNotQualified),
            UnassignedReason.PinnedMemberOverCapacity => verdict.Reject(WhatIfRejectionReason.ExceedsAvailableHours),
            _ => verdict,
        };
    }

    private static WhatIfImpactResponse Impact(PlanContent original, PlanContent edited, WhatIfPeople people)
    {
        Dictionary<Guid, string> names = PlanMemberNameBuilder.Build(people.All.Select(person => KeyValuePair.Create(person.Id, person.Name)), edited);

        HashSet<Guid> placeholders = [.. edited.Placeholders.Select(placeholder => placeholder.MemberId.Value)];
        Dictionary<Guid, decimal> before = original.Allocation.Loads.ToDictionary(load => load.MemberId.Value, load => load.AssignedHours);
        Dictionary<Guid, decimal> after = edited.Allocation.Loads.ToDictionary(load => load.MemberId.Value, load => load.AssignedHours);

        List<WhatIfMemberHoursResponse> hours =
        [
            .. before.Keys.Union(after.Keys)
                .Select(id => new WhatIfMemberHoursResponse(
                    id, names.GetValueOrDefault(id), placeholders.Contains(id), before.GetValueOrDefault(id, NoHours), after.GetValueOrDefault(id, NoHours)))
                .Where(row => row.FromHours != row.ToHours)
                .OrderBy(row => row.MemberName, StringComparer.OrdinalIgnoreCase)
                .ThenBy(row => row.MemberId),
        ];

        HashSet<string> unassignedBefore = [.. original.Allocation.Unassigned.Select(task => task.TaskId)];
        Dictionary<string, PlanTask> tasks = edited.Tasks.ToDictionary(task => task.TaskId);
        List<WhatIfUnassignedTaskResponse> newlyUnassigned =
        [
            .. edited.Allocation.Unassigned
                .Where(task => !unassignedBefore.Contains(task.TaskId) && tasks.ContainsKey(task.TaskId))
                .Select(task => new WhatIfUnassignedTaskResponse(task.TaskId, tasks[task.TaskId].Title, task.Reason)),
        ];

        return new WhatIfImpactResponse(hours, newlyUnassigned);
    }
}
