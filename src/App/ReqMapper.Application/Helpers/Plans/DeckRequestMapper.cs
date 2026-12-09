using ReqMapper.Agents.Abstractions.Presentation;
using ReqMapper.Application.Models.Planning;
using ReqMapper.Application.Models.Plans;

namespace ReqMapper.Application.Helpers.Plans;

/// <summary>
/// Copies a presented plan version, its blueprint and its risks into the deck library's own request. Every figure is the
/// one the plan view shows. The single regrouping is the skill gap list: it counts and sums the tasks the plan already marks as
/// skill gap, per skill (the plan view has no such list), so the deck and the page cannot disagree.
/// </summary>
internal static class DeckRequestMapper
{
    private const string UnnamedMember = "Unnamed member";
    private const string SkillGapStatus = nameof(PlanTaskStatus.SkillGap);

    public static DeckRequest Map(string projectName, PlanVersionResponse plan, BlueprintResponse? blueprint, DeckTone tone)
    {
        ArgumentNullException.ThrowIfNull(projectName);
        ArgumentNullException.ThrowIfNull(plan);

        PlanTotalsResponse totals = plan.Totals;

        return new DeckRequest(
            projectName,
            plan.Number,
            plan.CreatedAt,
            tone,
            plan.ProjectWeeks,
            new DeckTotals(
                totals.EpicCount,
                totals.StoryCount,
                totals.TaskCount,
                totals.EstimatedHours,
                totals.AssignedHours,
                totals.UnassignedHours,
                totals.SkillGapHours,
                totals.SkillGapTaskCount),
            new DeckPolicy(plan.Policy.CapacityCeiling, plan.Policy.MinimumSplitHours, plan.Policy.MaxTaskHours),
            [.. (blueprint?.Choices ?? []).Select(MapChoice)],
            MapEpics(plan),
            [.. plan.Members.Select(member => new DeckMember(
                member.MemberName ?? UnnamedMember, member.AvailableHours, member.AssignedHours, member.UtilisationPercent))],
            MapSkillGaps(plan),
            MapRisks(plan.Risks));
    }

    private static DeckStackChoice MapChoice(BlueprintChoiceResponse choice) =>
        new(
            choice.Layer,
            choice.Technology,
            choice.Origin,
            choice.PotentialGap,
            choice.Rationale,
            [.. choice.Evidence.Select(evidence => new DeckEvidence(evidence.Quote, evidence.DocumentName, evidence.Location))]);

    private static List<DeckEpic> MapEpics(PlanVersionResponse plan) =>
    [
        .. plan.Epics
            .Select(epic => new DeckEpic(
                epic.Title,
                epic.Rollup.EstimatedHours,
                [.. plan.Tasks.Where(task => task.EpicId == epic.EpicId).Select(MapTask)]))
            .Where(epic => epic.Tasks.Count > 0),
    ];

    private static DeckTask MapTask(PlanTaskResponse task) =>
        new(
            task.Title,
            task.SkillName,
            task.EstimatedHours,
            [.. task.Assignments.Select(assignment => new DeckAssignment(assignment.MemberName ?? UnnamedMember, assignment.Hours))],
            task.UnassignedReason);

    // A skill gap is a skill no member has; the recommendation is the risk review's own text for that skill when there is one.
    private static List<DeckSkillGap> MapSkillGaps(PlanVersionResponse plan) =>
    [
        .. plan.Tasks
            .Where(task => task.Status == SkillGapStatus)
            .GroupBy(task => task.SkillName, StringComparer.OrdinalIgnoreCase)
            .Select(group => new DeckSkillGap(
                group.Key,
                group.Count(),
                group.Sum(task => task.EstimatedHours),
                RecommendationFor(group.Key, plan.Risks))),
    ];

    private static string RecommendationFor(string skillName, PlanRisksResponse risks) =>
        risks.Unassignable
            .Where(risk => string.Equals(risk.SkillName, skillName, StringComparison.OrdinalIgnoreCase))
            .Select(risk => risk.Recommendation)
            .FirstOrDefault(text => !string.IsNullOrWhiteSpace(text))
        ?? $"Hire or upskill someone in {skillName}.";

    private static List<DeckRisk> MapRisks(PlanRisksResponse risks) =>
    [
        .. risks.Unassignable.Select(risk => new DeckRisk(
            "Unassignable task", risk.TaskTitle, risk.Recommendation ?? risk.Narrative ?? $"No member covers {risk.SkillName}.")),
        .. risks.Overloaded.Select(risk => new DeckRisk(
            "Overloaded member", risk.MemberName ?? UnnamedMember, risk.Narrative ?? "Move work to a member with spare capacity.")),
        .. risks.BusFactor.Select(risk => new DeckRisk(
            "Single point of knowledge", $"{risk.SkillName}: {risk.MemberName ?? UnnamedMember}", risk.Narrative ?? "Share this skill with a second member.")),
        .. risks.Bottlenecks.Select(risk => new DeckRisk(
            "Bottleneck task", risk.TaskTitle, risk.Narrative ?? "Start this task early or split it.")),
    ];
}
