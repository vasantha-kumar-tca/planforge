namespace ReqMapper.Agents.Abstractions.Risk;

/// <summary>Everything <see cref="IPlanRiskAnalyzer"/> found in one plan version.</summary>
/// <param name="Unassignable">Tasks nobody took, in task order.</param>
/// <param name="Overloaded">Members at or above the overload threshold, in pool order.</param>
/// <param name="BusFactor">Skills only one member holds, by skill key then pool order.</param>
/// <param name="Bottlenecks">Assigned tasks that block many others, in task order.</param>
public sealed record RiskFindings(
    IReadOnlyList<UnassignableTaskFinding> Unassignable,
    IReadOnlyList<OverloadFinding> Overloaded,
    IReadOnlyList<BusFactorFinding> BusFactor,
    IReadOnlyList<BottleneckFinding> Bottlenecks)
{
    /// <summary>True when no list holds a finding.</summary>
    public bool IsEmpty => Unassignable.Count == 0 && Overloaded.Count == 0 && BusFactor.Count == 0 && Bottlenecks.Count == 0;
}
