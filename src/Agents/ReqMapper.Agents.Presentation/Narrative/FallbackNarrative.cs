using ReqMapper.Agents.Abstractions.Presentation;
using ReqMapper.Agents.Presentation.Planning;

namespace ReqMapper.Agents.Presentation.Narrative;

/// <summary>
/// The fixed wording a deck uses when the agent cannot supply usable text. Every sentence is a template that reads its figures
/// from the request, so the deck says the same thing the plan view says, with or without a model.
/// </summary>
internal static class FallbackNarrative
{
    public static DeckNarrative For(DeckRequest request, DeckOutline outline)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(outline);

        return new DeckNarrative(Summary(request), [.. outline.Sections.Select(section => new DeckSectionText(section, TextFor(section, request)))]);
    }

    /// <summary>The fixed text of one section.</summary>
    public static string TextFor(string section, DeckRequest request) =>
        section switch
        {
            DeckSections.Stack => $"{DeckFormat.Count(request.Stack.Count(StackOrigin.IsMandated))} technologies are mandated by the requirements; {DeckFormat.Count(request.Stack.Count(choice => !StackOrigin.IsMandated(choice)))} are proposed from the team's skills.",
            DeckSections.Timeline => $"The plan spans {DeckFormat.Number(request.ProjectWeeks)} weeks: {DeckFormat.Hours(request.Totals.AssignedHours)} of {DeckFormat.Hours(request.Totals.EstimatedHours)} estimated hours are assigned.",
            DeckSections.Utilisation => $"{DeckFormat.Count(request.Members.Count)} team members share the assigned hours.",
            DeckSections.RisksAndGaps => $"{DeckFormat.Count(request.SkillGaps.Count)} skill gaps and {DeckFormat.Count(request.Risks.Count)} risks were found in this plan.",
            DeckSections.Decisions => "Each skill gap needs a decision: hire, upskill or accept the risk.",
            DeckSections.Blueprint => $"{DeckFormat.Count(request.Stack.Count)} technology choices, each with its origin and the evidence from the requirements.",
            DeckSections.Breakdown => $"{DeckFormat.Count(request.Totals.EpicCount)} epics and {DeckFormat.Count(request.Totals.TaskCount)} tasks, with their skills, hours and assignees.",
            DeckSections.Assignments => "The tasks and hours given to each team member.",
            DeckSections.SkillGaps => $"{DeckFormat.Count(request.SkillGaps.Count)} skills are missing from the team.",
            DeckSections.Risks => $"{DeckFormat.Count(request.Risks.Count)} overload, bus-factor or bottleneck findings.",
            DeckSections.Assumptions => "The planning policy and dates this plan was built with.",
            _ => string.Empty,
        };

    private static string Summary(DeckRequest request) =>
        $"Version {DeckFormat.Count(request.VersionNumber)} of {request.ProjectName} has {DeckFormat.Count(request.Totals.TaskCount)} tasks estimated at "
        + $"{DeckFormat.Hours(request.Totals.EstimatedHours)} hours. {DeckFormat.Hours(request.Totals.AssignedHours)} hours are assigned and "
        + $"{DeckFormat.Hours(request.Totals.SkillGapHours)} hours need a skill the team does not have.";
}
