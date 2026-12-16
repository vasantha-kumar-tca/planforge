using PlanForge.Agents.Abstractions.Matching;
using PlanForge.Agents.Abstractions.Planning;
using PlanForge.Agents.Abstractions.Risk;
using PlanForge.Agents.Allocation;

namespace PlanForge.Agents.Risk;

/// <summary>
/// The library's implementation of <see cref="IPlanRiskAnalyzer"/>: the deterministic risk rules of ADR 0042. It never
/// calls a model, and the same request always gives the same findings with the same ids (<c>R1</c>... in the order
/// unassignable, overloaded, bus factor, bottleneck). A task nobody took is only ever unassignable: the other rules look
/// at assigned tasks.
/// </summary>
public sealed class PlanRiskAnalyzer : IPlanRiskAnalyzer
{
    /// <inheritdoc />
    public RiskFindings Analyse(RiskAnalysisRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        ThrowIfInvalid(request);

        RiskPlanView plan = new(request);
        int issued = 0;
        string NextId() => $"R{++issued}";

        IReadOnlyList<UnassignableTaskFinding> unassignable = FindUnassignable(plan, NextId);
        IReadOnlyList<OverloadFinding> overloaded = FindOverloaded(plan, NextId);
        IReadOnlyList<BusFactorFinding> busFactor = FindBusFactor(plan, NextId);
        IReadOnlyList<BottleneckFinding> bottlenecks = FindBottlenecks(plan, [.. overloaded.Select(finding => finding.MemberId)], NextId);

        return new RiskFindings(unassignable, overloaded, busFactor, bottlenecks);
    }

    private static void ThrowIfInvalid(RiskAnalysisRequest request)
    {
        ArgumentNullException.ThrowIfNull(request.Input);
        ArgumentNullException.ThrowIfNull(request.Allocation);
        ArgumentNullException.ThrowIfNull(request.Policy);
        AllocationRequestValidator.ThrowIfInvalid(request.Input);

        if (request.Policy.OverloadThresholdPercent is <= 0m or > 100m)
        {
            throw new ArgumentException("The overload threshold must be above 0 and at most 100 percent.", nameof(request));
        }

        if (request.Policy.BottleneckMinimumDependants < 1)
        {
            throw new ArgumentException("A bottleneck needs at least one dependant.", nameof(request));
        }
    }

    private static List<UnassignableTaskFinding> FindUnassignable(RiskPlanView plan, Func<string> nextId)
    {
        List<UnassignableTaskFinding> findings = [];
        foreach (PlanTask task in plan.Tasks.Where(task => plan.UnassignedReasons.ContainsKey(task.TaskId)))
        {
            UnassignedReason reason = plan.UnassignedReasons[task.TaskId];
            IReadOnlyList<UpskillCandidate> candidates = IsPinCaused(reason) ? [] : plan.UpskillCandidatesFor(task);
            findings.Add(new UnassignableTaskFinding(nextId(), task.TaskId, reason, candidates));
        }

        return findings;
    }

    private static bool IsPinCaused(UnassignedReason reason) =>
        reason is UnassignedReason.PinnedMemberNotQualified or UnassignedReason.PinnedMemberOverCapacity;

    private static List<OverloadFinding> FindOverloaded(RiskPlanView plan, Func<string> nextId) =>
    [
        .. plan.OverloadedLoads.Select(load => new OverloadFinding(nextId(), load.MemberId, load.AssignedHours, load.AvailableHours)),
    ];

    private static List<BusFactorFinding> FindBusFactor(RiskPlanView plan, Func<string> nextId)
    {
        Dictionary<(string SkillKey, MemberId MemberId), List<string>> tasksBySoleHolder = [];
        foreach (PlanTask task in plan.AssignedTasks)
        {
            IReadOnlyList<MemberId> holders = plan.HoldersOf(task);
            if (holders.Count == 1)
            {
                (string, MemberId) key = (plan.Matcher.GroupKey(task.SkillKey), holders[0]);
                tasksBySoleHolder.TryAdd(key, []);
                tasksBySoleHolder[key].Add(task.TaskId);
            }
        }

        return
        [
            .. tasksBySoleHolder
                .OrderBy(entry => entry.Key.SkillKey, StringComparer.Ordinal)
                .ThenBy(entry => plan.PoolPosition(entry.Key.MemberId))
                .Select(entry => new BusFactorFinding(nextId(), entry.Key.SkillKey, entry.Key.MemberId, entry.Value)),
        ];
    }

    private static List<BottleneckFinding> FindBottlenecks(RiskPlanView plan, HashSet<MemberId> overloaded, Func<string> nextId)
    {
        List<BottleneckFinding> findings = [];
        foreach (PlanTask task in plan.AssignedTasks)
        {
            IReadOnlyList<string> dependants = plan.DependantsOf(task);
            if (dependants.Count < plan.Policy.BottleneckMinimumDependants)
            {
                continue;
            }

            IReadOnlyList<MemberId> holders = plan.HoldersOf(task);
            MemberId[] overloadedAssignees = [.. plan.AssigneesOf(task).Where(overloaded.Contains)];
            if (holders.Count == 1)
            {
                findings.Add(new BottleneckFinding(nextId(), task.TaskId, dependants, BottleneckCause.SingleQualifiedMember, holders));
            }
            else if (overloadedAssignees.Length > 0)
            {
                findings.Add(new BottleneckFinding(nextId(), task.TaskId, dependants, BottleneckCause.OverloadedAssignee, overloadedAssignees));
            }
        }

        return findings;
    }
}
