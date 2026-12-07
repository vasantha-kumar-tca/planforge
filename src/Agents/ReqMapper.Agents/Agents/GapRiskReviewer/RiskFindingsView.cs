namespace ReqMapper.Agents.Agents.GapRiskReviewer;

/// <summary>The findings C# computed, as the Gap and Risk Reviewer reads them: plain data for the user message. Members by id only.</summary>
/// <param name="Unassignable">Tasks nobody took.</param>
/// <param name="Overloaded">Members at or above the overload threshold.</param>
/// <param name="BusFactor">Skills only one member holds.</param>
/// <param name="Bottlenecks">Tasks that block many others.</param>
internal sealed record RiskFindingsView(
    IReadOnlyList<UnassignableView> Unassignable,
    IReadOnlyList<OverloadedView> Overloaded,
    IReadOnlyList<BusFactorView> BusFactor,
    IReadOnlyList<BottleneckView> Bottlenecks);

/// <summary>An unassignable task. <paramref name="UpskillCandidates"/> is empty for a pin-caused reason.</summary>
internal sealed record UnassignableView(string FindingId, string TaskId, string Reason, IReadOnlyList<UpskillCandidateView> UpskillCandidates);

/// <summary>A member who could be upskilled: their proficiency now and their free hours.</summary>
internal sealed record UpskillCandidateView(string MemberId, int CurrentProficiency, decimal FreeHours);

/// <summary>An overloaded member.</summary>
internal sealed record OverloadedView(string FindingId, string MemberId, decimal AssignedHours, decimal AvailableHours);

/// <summary>A skill one member holds for the listed tasks.</summary>
internal sealed record BusFactorView(string FindingId, string SkillKey, string MemberId, IReadOnlyList<string> TaskIds);

/// <summary>A task that many others depend on.</summary>
internal sealed record BottleneckView(string FindingId, string TaskId, IReadOnlyList<string> DependantTaskIds, string Cause, IReadOnlyList<string> MemberIds);
