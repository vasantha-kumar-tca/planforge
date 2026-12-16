using System.Globalization;
using System.Text;
using System.Text.Json;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using PlanForge.Agents.Abstractions;
using PlanForge.Agents.Abstractions.Presentation;
using PlanForge.Agents.Presentation.Planning;

namespace PlanForge.Agents.Presentation.Narrative;

/// <summary>
/// The Presentation agent: one Microsoft Agent Framework call, no tools, that returns a <see cref="DeckNarrative"/> as structured
/// output. It writes prose only; it is never asked for a figure or a slide. A model failure is not caught here: the caller owns what it means.
/// </summary>
internal static class PresentationAgent
{
    private const string StartOfData = "<plan_data>";
    private const string EndOfData = "</plan_data>";

    /// <summary>Asks the model for the narrative. Returns <see langword="null"/> when the answer is not a valid <see cref="DeckNarrative"/>.</summary>
    public static async Task<DeckNarrative?> WriteAsync(IChatClient client, DeckRequest request, DeckOutline outline, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(client);

        ChatClientAgent agent = new(
            client,
            new ChatClientAgentOptions
            {
                Id = AgentNames.Presentation,
                Name = AgentNames.Presentation,
                ChatOptions = new ChatOptions { Instructions = PlanDeckSkill.Instructions },
            });
        AgentRunOptions runOptions = new() { ResponseFormat = ResponseFormat() };

        AgentResponse response = await agent.RunAsync(
            [new ChatMessage(ChatRole.User, UserMessage(request, outline))], session: null, runOptions, cancellationToken);

        return Read(response.Text);
    }

    private static ChatResponseFormatJson ResponseFormat() =>
        ChatResponseFormat.ForJsonSchema(
            AIJsonUtilities.CreateJsonSchema(typeof(DeckNarrative), serializerOptions: PresentationJsonContext.Default.Options),
            schemaName: nameof(DeckNarrative));

    private static DeckNarrative? Read(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        try
        {
            DeckNarrative? narrative = JsonSerializer.Deserialize(text, PresentationJsonContext.Default.DeckNarrative);

            return narrative is null || DeckNarrativeVerifier.IsIncomplete(narrative) ? null : narrative;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    // The plan data is untrusted text from uploaded documents, so it sits in one delimited block. It holds names and figures only:
    // no requirement text, no rationale and no evidence quotes.
    private static string UserMessage(DeckRequest request, DeckOutline outline)
    {
        StringBuilder message = new();
        message.AppendLine(CultureInfo.InvariantCulture, $"Tone: {request.Tone}");
        message.AppendLine(CultureInfo.InvariantCulture, $"Sections you may write about: {string.Join(", ", outline.Sections)}");
        message.AppendLine(StartOfData);
        AppendPlanData(message, request);
        message.AppendLine(EndOfData);

        return message.ToString();
    }

    private static void AppendPlanData(StringBuilder data, DeckRequest request)
    {
        DeckTotals totals = request.Totals;
        data.AppendLine(CultureInfo.InvariantCulture, $"Project: {Clean(request.ProjectName)}, version {DeckFormat.Count(request.VersionNumber)}");
        data.AppendLine(CultureInfo.InvariantCulture, $"Weeks: {DeckFormat.Number(request.ProjectWeeks)}");
        data.AppendLine(CultureInfo.InvariantCulture, $"Epics: {DeckFormat.Count(totals.EpicCount)}; stories: {DeckFormat.Count(totals.StoryCount)}; tasks: {DeckFormat.Count(totals.TaskCount)}");
        data.AppendLine(CultureInfo.InvariantCulture, $"Hours estimated: {DeckFormat.Hours(totals.EstimatedHours)}; assigned: {DeckFormat.Hours(totals.AssignedHours)}; unassigned: {DeckFormat.Hours(totals.UnassignedHours)}; skill gap: {DeckFormat.Hours(totals.SkillGapHours)} ({DeckFormat.Count(totals.SkillGapTaskCount)} tasks)");

        foreach (DeckStackChoice choice in request.Stack)
        {
            data.AppendLine(CultureInfo.InvariantCulture, $"Technology: {Clean(choice.Layer)}: {Clean(choice.Technology)} ({Clean(choice.Origin)}{(choice.PotentialGap ? ", potential gap" : string.Empty)})");
        }

        foreach (DeckEpic epic in request.Epics)
        {
            data.AppendLine(CultureInfo.InvariantCulture, $"Epic: {Clean(epic.Title)} ({DeckFormat.Hours(epic.EstimatedHours)} h)");
        }

        foreach (DeckMember member in request.Members)
        {
            data.AppendLine(CultureInfo.InvariantCulture, $"Member: {Clean(member.Name)}, assigned {DeckFormat.Hours(member.AssignedHours)} of {DeckFormat.Hours(member.AvailableHours)} h, utilisation {DeckFormat.Percent(member.UtilisationPercent)}");
        }

        foreach (DeckSkillGap gap in request.SkillGaps)
        {
            data.AppendLine(CultureInfo.InvariantCulture, $"Skill gap: {Clean(gap.SkillName)}, {DeckFormat.Count(gap.TaskCount)} tasks, {DeckFormat.Hours(gap.Hours)} h");
        }

        foreach (DeckRisk risk in request.Risks)
        {
            data.AppendLine(CultureInfo.InvariantCulture, $"Risk: {risk.Kind}, {Clean(risk.Subject)}");
        }
    }

    // A name must not be able to close the data block or start a new line of instructions. Encoding every angle bracket leaves no
    // tag to assemble, however the pieces are nested.
    private static string Clean(string text) =>
        text.Replace("<", "&lt;", StringComparison.Ordinal)
            .Replace(">", "&gt;", StringComparison.Ordinal)
            .ReplaceLineEndings(" ");
}
