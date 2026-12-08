using System.Globalization;
using System.Text.Json;
using Microsoft.Extensions.AI;
using ReqMapper.Agents.Abstractions;
using ReqMapper.Agents.Abstractions.Matching;
using ReqMapper.Agents.Abstractions.Risk;
using ReqMapper.Agents.Abstractions.Streaming;
using ReqMapper.Agents.Agents.ResourceMatcher;
using ReqMapper.Agents.Allocation;
using ReqMapper.Agents.Prompts;

namespace ReqMapper.Agents.Agents.GapRiskReviewer;

/// <summary>
/// Builds the Gap and Risk Reviewer's model call and runs it through <see cref="AgentStepRunner"/>. The system prompt carries
/// no plan data. The hierarchy and the findings travel as JSON inside delimited blocks of the user message; JSON escaping
/// keeps a quote from closing a block. The agent has no in-process tools: C# already found everything and listed the upskill candidates. It may get the host's external documentation tools (ADR 0015).
/// Members appear by id only, never by name.
/// </summary>
internal sealed class GapRiskReviewerStep(PromptLibrary prompts, AgentStepRunner runner)
{
    private const string PlanBlockName = "plan";
    private const string FindingsBlockName = "findings";

    /// <summary>Only the narrative text streams. The recommendation and member are unchecked until C# verifies them.</summary>
    private static readonly string[] _streamedFields = ["narratives.text"];

    /// <summary>Asks the model to explain the findings and choose Hire or Upskill. Client exceptions propagate to the caller, who owns them.</summary>
    public Task<AgentStepResult<RiskReviewProposal>> ReviewAsync(IChatClient client, RiskReviewRequest request, IAgentTextSink? textSink, IExternalToolCallSink? callSink, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(client);
        ArgumentNullException.ThrowIfNull(request);

        AgentStep<RiskReviewProposal> step = new(
            AgentNames.GapRiskReviewer,
            client,
            Instructions(),
            UserMessage(request),
            AgentsJsonContext.Default.RiskReviewProposal)
        {
            StreamedFields = _streamedFields,
            TextSink = textSink,
            CallSink = callSink,
        };

        return runner.RunAsync(step, cancellationToken);
    }

    internal static string UserMessage(RiskReviewRequest request) =>
        Block(PlanBlockName, JsonSerializer.Serialize(MatcherPlan.From(request.Epics, request.Stories, request.Input.Tasks), AgentsJsonContext.Default.MatcherPlan))
        + Environment.NewLine
        + Block(FindingsBlockName, JsonSerializer.Serialize(FindingsView(request.Findings), AgentsJsonContext.Default.RiskFindingsView));

    private string Instructions() =>
        prompts.Render(
            AgentNames.GapRiskReviewer,
            new Dictionary<string, string>
            {
                ["max_text_characters"] = AllocationReviewLimits.MaxTextCharacters.ToString(CultureInfo.InvariantCulture),
            });

    private static RiskFindingsView FindingsView(RiskFindings findings) =>
        new(
            [.. findings.Unassignable.Select(UnassignableView)],
            [.. findings.Overloaded.Select(f => new OverloadedView(f.FindingId, Id(f.MemberId), f.AssignedHours, f.AvailableHours))],
            [.. findings.BusFactor.Select(f => new BusFactorView(f.FindingId, f.SkillKey, Id(f.MemberId), f.TaskIds))],
            [.. findings.Bottlenecks.Select(f => new BottleneckView(f.FindingId, f.TaskId, f.DependantTaskIds, f.Cause.ToString(), [.. f.MemberIds.Select(Id)]))]);

    private static UnassignableView UnassignableView(UnassignableTaskFinding finding) =>
        new(
            finding.FindingId,
            finding.TaskId,
            finding.Reason.ToString(),
            [.. finding.UpskillCandidates.Select(c => new UpskillCandidateView(Id(c.MemberId), c.CurrentProficiency, c.FreeHours))]);

    private static string Id(MemberId memberId) => memberId.Value.ToString("D");

    private static string Block(string name, string json) =>
        $"<{name}>{Environment.NewLine}{json}{Environment.NewLine}</{name}>";
}
