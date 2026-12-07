using System.Globalization;
using System.Text.Json;
using Microsoft.Extensions.AI;
using ReqMapper.Agents.Abstractions;
using ReqMapper.Agents.Abstractions.Allocation;
using ReqMapper.Agents.Abstractions.Matching;
using ReqMapper.Agents.Abstractions.Streaming;
using ReqMapper.Agents.Allocation;
using ReqMapper.Agents.Prompts;
using ReqMapper.Agents.Tools;

namespace ReqMapper.Agents.Agents.ResourceMatcher;

/// <summary>
/// Builds the Resource Matcher's model call and runs it through <see cref="AgentStepRunner"/>. The system prompt carries
/// no plan data. The hierarchy, the members and the allocation travel as JSON inside delimited blocks of the user
/// message; JSON escaping keeps a quote from closing a block. The agent gets one tool, which re-runs the allocator.
/// Members appear by id only, never by name.
/// </summary>
internal sealed class ResourceMatcherStep(PromptLibrary prompts, AgentStepRunner runner, AllocationSuggestionChecker checker)
{
    private const string PlanBlockName = "plan";
    private const string MembersBlockName = "members";
    private const string AllocationBlockName = "allocation";

    /// <summary>
    /// Only the explanation text streams. A suggestion (its reason or its pins) never does: C# has not checked it yet
    /// (ADR 0014), and the path is exact, so no other property named <c>text</c> can match.
    /// </summary>
    private static readonly string[] _streamedFields = ["explanations.text"];

    /// <summary>Asks the model to explain the allocation and suggest pins. Only explanation text goes to <paramref name="textSink"/>, which may be <see langword="null"/>. Client exceptions propagate to the caller, who owns them.</summary>
    public Task<AgentStepResult<AllocationCommentary>> ReviewAsync(IChatClient client, AllocationReviewRequest request, IAgentTextSink? textSink, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(client);
        ArgumentNullException.ThrowIfNull(request);

        AgentStep<AllocationCommentary> step = new(
            AgentNames.ResourceMatcher,
            client,
            Instructions(),
            UserMessage(request),
            AgentsJsonContext.Default.AllocationCommentary)
        {
            Tools = [CheckAllocationAdjustmentTool.Create(checker, request.Input, request.Allocation)],
            StreamedFields = _streamedFields,
            TextSink = textSink,
        };

        return runner.RunAsync(step, cancellationToken);
    }

    internal static string UserMessage(AllocationReviewRequest request) =>
        Block(PlanBlockName, JsonSerializer.Serialize(PlanView(request), AgentsJsonContext.Default.MatcherPlan))
        + Environment.NewLine
        + Block(MembersBlockName, JsonSerializer.Serialize(MemberViews(request), AgentsJsonContext.Default.MatcherMemberArray))
        + Environment.NewLine
        + Block(AllocationBlockName, JsonSerializer.Serialize(AllocationView(request), AgentsJsonContext.Default.MatcherAllocation));

    private string Instructions() =>
        prompts.Render(
            AgentNames.ResourceMatcher,
            new Dictionary<string, string>
            {
                ["max_suggestions"] = Text(AllocationReviewLimits.MaxSuggestions),
                ["max_pins_per_suggestion"] = Text(AllocationReviewLimits.MaxPinsPerSuggestion),
                ["max_text_characters"] = Text(AllocationReviewLimits.MaxTextCharacters),
            });

    private static MatcherPlan PlanView(AllocationReviewRequest request) =>
        new(
            [.. request.Epics.Select(epic => new MatcherEpic(epic.EpicId, epic.Title))],
            [.. request.Stories.Select(story => new MatcherStory(story.StoryId, story.EpicId, story.Title))],
            [.. request.Input.Tasks.Select(task => new MatcherTask(
                task.TaskId, task.StoryId, task.Title, task.Layer, task.SkillName, task.SkillKey, task.MinimumProficiency, task.EstimatedHours, task.DependsOn))]);

    private static MatcherMember[] MemberViews(AllocationReviewRequest request) =>
        [.. request.Allocation.Loads.Select(load => new MatcherMember(
            Id(load.MemberId),
            [.. SkillsOf(request.Input.Pool, load.MemberId).Select(skill => new MatcherSkill(skill.SkillKey, skill.Proficiency))],
            load.AvailableHours,
            load.AssignedHours))];

    private static IReadOnlyList<SkillLevel> SkillsOf(PoolAvailability pool, MemberId memberId) =>
        pool.Members.FirstOrDefault(member => member.MemberId == memberId)?.Skills ?? [];

    private static MatcherAllocation AllocationView(AllocationReviewRequest request) =>
        new(
            [.. request.Allocation.Assignments.Select(a => new MatcherAssignment(a.TaskId, Id(a.MemberId), a.Hours))],
            [.. request.Allocation.Unassigned.Select(u => new MatcherUnassigned(u.TaskId, u.Reason.ToString()))],
            [.. request.Allocation.StoryOwners.Select(owner => new MatcherStoryOwner(owner.StoryId, Id(owner.MemberId)))],
            [.. request.Input.Pins.Select(pin => new MatcherPin(pin.TaskId, Id(pin.MemberId)))]);

    private static string Id(MemberId memberId) => memberId.Value.ToString("D");

    private static string Text(int value) => value.ToString(CultureInfo.InvariantCulture);

    private static string Block(string name, string json) =>
        $"<{name}>{Environment.NewLine}{json}{Environment.NewLine}</{name}>";
}
