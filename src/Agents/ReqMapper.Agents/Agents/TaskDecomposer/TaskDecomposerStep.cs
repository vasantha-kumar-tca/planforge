using System.Globalization;
using System.Text.Json;
using Microsoft.Extensions.AI;
using ReqMapper.Agents.Abstractions;
using ReqMapper.Agents.Abstractions.Planning;
using ReqMapper.Agents.Abstractions.Streaming;
using ReqMapper.Agents.Agents.SolutionArchitect;
using ReqMapper.Agents.Prompts;
using ReqMapper.Agents.Tasks;
using ReqMapper.Agents.Tools;

namespace ReqMapper.Agents.Agents.TaskDecomposer;

/// <summary>
/// Builds the Task Decomposer's model call and runs it through <see cref="AgentStepRunner"/>. The system prompt carries
/// no document text. The approved blueprint and the digest travel as JSON inside delimited blocks of the user message;
/// JSON escaping keeps a quote from closing a block. The agent gets the vocabulary and graph tools, and nothing else.
/// </summary>
internal sealed class TaskDecomposerStep(PromptLibrary prompts, AgentStepRunner runner)
{
    private const string BlueprintBlockName = "approved_blueprint";
    private const string DigestBlockName = "requirements_digest";
    private const string ErrorsBlockName = "verification_errors";

    /// <summary>The titles of epics, stories and tasks stream as draft text.</summary>
    private static readonly string[] _streamedFields = ["epics.title", "epics.stories.title", "epics.stories.tasks.title"];

    /// <summary>
    /// Asks the model for an epic, story and task breakdown. <paramref name="previousErrors"/> is empty on the first round; on the repair
    /// round it lists what the verifier found wrong. <paramref name="textSink"/> receives the draft text, or is <see langword="null"/> for none.
    /// Client exceptions propagate to the caller, who owns them.
    /// </summary>
    public Task<AgentStepResult<PlanHierarchyProposal>> ProposeAsync(
        IChatClient client,
        TechBlueprint blueprint,
        RequirementsDigest digest,
        SkillVocabulary vocabulary,
        AllocationPolicy policy,
        IReadOnlyList<string> previousErrors,
        IAgentTextSink? textSink,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(client);
        ArgumentNullException.ThrowIfNull(blueprint);
        ArgumentNullException.ThrowIfNull(digest);
        ArgumentNullException.ThrowIfNull(vocabulary);
        ArgumentNullException.ThrowIfNull(policy);
        ArgumentNullException.ThrowIfNull(previousErrors);

        AgentStep<PlanHierarchyProposal> step = new(
            AgentNames.TaskDecomposer,
            client,
            Instructions(policy),
            UserMessage(blueprint, digest, previousErrors),
            AgentsJsonContext.Default.PlanHierarchyProposal)
        {
            Tools = [ListSkillVocabularyTool.Create(vocabulary), ValidatePlanHierarchyTool.Create()],
            StreamedFields = _streamedFields,
            TextSink = textSink,
        };

        return runner.RunAsync(step, cancellationToken);
    }

    private string Instructions(AllocationPolicy policy) =>
        prompts.Render(
            AgentNames.TaskDecomposer,
            new Dictionary<string, string>
            {
                ["max_epics"] = Text(PlanHierarchyVerifier.MaxEpics),
                ["max_stories"] = Text(PlanHierarchyVerifier.MaxStories),
                ["max_tasks"] = Text(PlanHierarchyVerifier.MaxTasks),
                ["max_description_characters"] = Text(PlanHierarchyVerifier.MaxDescriptionLength),
                ["max_title_characters"] = Text(PlanHierarchyVerifier.MaxTitleLength),
                ["min_proficiency"] = Text(PlanHierarchyVerifier.MinProficiency),
                ["max_proficiency"] = Text(PlanHierarchyVerifier.MaxProficiency),
                ["max_task_hours"] = policy.MaxTaskHours.ToString(CultureInfo.InvariantCulture),
                ["max_decimals"] = Text(PlanHierarchyVerifier.MaxHourDecimals),
            });

    internal static string UserMessage(TechBlueprint blueprint, RequirementsDigest digest, IReadOnlyList<string> previousErrors)
    {
        string message =
            Block(BlueprintBlockName, JsonSerializer.Serialize(View(blueprint), AgentsJsonContext.Default.DecomposerBlueprint))
            + Environment.NewLine
            + Block(DigestBlockName, JsonSerializer.Serialize(SolutionArchitectStep.View(digest), AgentsJsonContext.Default.ArchitectDigest));

        return previousErrors.Count == 0
            ? message
            : message + Environment.NewLine + Block(ErrorsBlockName, JsonSerializer.Serialize(previousErrors.ToArray(), AgentsJsonContext.Default.StringArray));
    }

    private static DecomposerBlueprint View(TechBlueprint blueprint) =>
        new([.. blueprint.Choices.Select(choice => new DecomposerLayer(choice.Layer, choice.Technology, choice.SkillName))]);

    private static string Text(int value) => value.ToString(CultureInfo.InvariantCulture);

    private static string Block(string name, string json) =>
        $"<{name}>{Environment.NewLine}{json}{Environment.NewLine}</{name}>";
}
