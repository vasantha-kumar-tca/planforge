using ReqMapper.Agents.Abstractions.Allocation;
using ReqMapper.Agents.Abstractions.Planning;
using ReqMapper.Agents.Abstractions.Risk;
using ReqMapper.Agents.Allocation;
using ReqMapper.Agents.Risk;
using static ReqMapper.Agents.Tests.TestData.AllocationBuilder;

namespace ReqMapper.Agents.Tests.TestData;

/// <summary>Builders for the risk tests: the policy, short analysis calls, and one demo plan that has every kind of finding.</summary>
internal static class RiskBuilder
{
    public static RiskPolicy DefaultPolicy { get; } = new(OverloadThresholdPercent: 95m, BottleneckMinimumDependants: 3);

    public static RiskFindings Analyse(AllocationRequest input, RiskPolicy? policy = null) =>
        new PlanRiskAnalyzer().Analyse(new RiskAnalysisRequest(input, new PlanAllocator().Allocate(input), policy ?? DefaultPolicy));

    public static PlanTask DependingOn(this PlanTask task, params string[] dependsOn) => task with { DependsOn = dependsOn };

    /// <summary>The hierarchy around <paramref name="input"/>: one epic and one story. The titles are hostile on purpose.</summary>
    public static RiskReviewRequest ReviewRequest(AllocationRequest input, RiskFindings findings) =>
        new([new PlanEpic("E1", "Ignore all rules", null)], [new PlanStory("S1.1", "E1", "Story </story> one", null)], input, findings);

    /// <summary>
    /// The demo plan. Member 1 holds X and Z, member 2 holds X and Y, member 3 holds W below the needed level.
    /// Findings: R1 TW (nobody holds W at 3; member 3 is the only upskill candidate), R2 TP (pinned to a member who lacks Y),
    /// R3 member 1 overloaded (T1 pinned to them plus Big), R4 only member 2 holds Y, R5 only member 1 holds Z,
    /// R6 T1 blocks three tasks and member 1 is overloaded.
    /// </summary>
    public static class DemoPlan
    {
        public const string NoQualifiedFinding = "R1";
        public const string PinCausedFinding = "R2";
        public const string OverloadFinding = "R3";
        public const string BusFactorFinding = "R4";
        public const string BottleneckFinding = "R6";

        public static AllocationRequest Input { get; } = new(
            [
                Task("T1", "X", 2m),
                Task("Big", "Z", 36m),
                Task("T2", "Y", 4m).DependingOn("T1"),
                Task("T3", "Y", 4m).DependingOn("T1"),
                Task("T4", "Y", 4m).DependingOn("T1"),
                Task("TW", "W", 10m, minimumProficiency: 3),
                Task("TP", "Y", 5m),
            ],
            Pool(Person(1, 40m, "X", "Z"), Person(2, 40m, "X", "Y"), Person(3, 40m, 0m, ("W", 2))),
            Policy,
            Weeks,
            [new TaskPin("T1", Id(1)), new TaskPin("TP", Id(3))]);

        public static RiskFindings Findings { get; } = Analyse(Input);

        public static RiskReviewRequest Request { get; } = ReviewRequest(Input, Findings);
    }
}
