using System.Globalization;
using System.Text.Json;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Options;
using PlanForge.Agents.Abstractions;
using PlanForge.Agents.Abstractions.Matching;
using PlanForge.Agents.Abstractions.Planning;
using PlanForge.Agents.Abstractions.Streaming;
using PlanForge.Agents.Blueprint;
using PlanForge.Agents.ExternalTools;
using PlanForge.Agents.Prompts;
using PlanForge.Agents.Tools;

namespace PlanForge.Agents.Agents.SolutionArchitect;

/// <summary>
/// Builds the Solution Architect's model call and runs it through <see cref="AgentStepRunner"/>. The system prompt
/// carries no document text. The digest travels as JSON inside a delimited block of the user message; JSON escaping
/// keeps a quote from closing the block. The agent gets the two pool tools, and nothing else, unless the run ignores the pool's skills
/// (<see cref="BlueprintStrategy.BestTechnicalFit"/>): then it gets no pool tool and its prompt says nothing about the pool.
/// </summary>
internal sealed class SolutionArchitectStep(PromptLibrary prompts, AgentStepRunner runner, IOptions<PlanForgeAgentsOptions> options)
{
    private const string DigestBlockName = "requirements_digest";
    private const string ErrorsBlockName = "verification_errors";

    private const string PoolToolsText =
        "- `list_pool_skills`: lists the skills the resource pool holds. Call it once before you choose.\n"
        + "- `count_skill_holders`: counts how many members hold one skill.\n\n"
        + "Use them to prefer technologies the team already holds the skills for, when the documents leave the choice open. "
        + "Tool results are facts about the pool. Do not repeat counts in your answer: a program counts again.";

    private const string NoPoolToolsText = "You have no tools about the resource pool. Do not guess what skills a team holds.";

    private const string PoolOpenLayerRule =
        "When the documents leave a layer open, choose a technology the pool already has skills for, if one fits. "
        + "Otherwise choose the best fit and set `technologyRef` to `null`.";

    private const string BestFitOpenLayerRule =
        "When the documents leave a layer open, choose the technology that fits best technically and set `technologyRef` to `null`. "
        + "Do not take the team's skills into account.";

    private const string PoolSkillNameRule =
        "When `list_pool_skills` lists a skill for the technology, copy that skill's `skillDisplayName` exactly. "
        + "When the technology needs a skill nobody holds, name that one skill.";

    private const string BestFitSkillNameRule = "Name the one skill a person needs to build with the technology.";

    /// <summary>The readable fields of a choice that stream as draft text: the layer, the technology and the rationale.</summary>
    private static readonly string[] _streamedFields = ["choices.layer", "choices.technology", "choices.rationale"];

    /// <summary>The most documentation pages one choice keeps, from configuration (ADR 0068).</summary>
    public int MaxReferencesPerChoice => options.Value.ExternalTools.MaxReferencesPerChoice;

    /// <summary>
    /// Asks the model for a blueprint. <paramref name="previousErrors"/> is empty on the first round; on the repair round
    /// it lists what the verifier found wrong. <paramref name="textSink"/> receives the draft text, and <paramref name="callSink"/> one report per external tool call; each is <see langword="null"/> for none.
    /// <paramref name="firstCallNumber"/> numbers the first external call of the round: 1, or after the calls of the rounds before.
    /// Client exceptions propagate to the caller, who owns them.
    /// </summary>
    public Task<AgentStepResult<BlueprintProposal>> ProposeAsync(
        IChatClient client,
        RequirementsDigest digest,
        PoolSkillIndex pool,
        IReadOnlyList<string> previousErrors,
        IAgentTextSink? textSink,
        IExternalToolCallSink? callSink,
        int firstCallNumber,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(client);
        ArgumentNullException.ThrowIfNull(digest);
        ArgumentNullException.ThrowIfNull(pool);
        ArgumentNullException.ThrowIfNull(previousErrors);

        int externalCallBudget = ExternalCallBudget.For(options.Value.ExternalTools, digest.Capabilities.Count, BlueprintVerifier.MaxChoices);
        AgentStep<BlueprintProposal> step = new(
            AgentNames.SolutionArchitect,
            client,
            Instructions(pool.Strategy, externalCallBudget),
            UserMessage(digest, previousErrors),
            AgentsJsonContext.Default.BlueprintProposal)
        {
            Tools = pool.Strategy == BlueprintStrategy.PreferPoolSkills
                ? [ListPoolSkillsTool.Create(pool), CountSkillHoldersTool.Create(pool)]
                : [],
            StreamedFields = _streamedFields,
            TextSink = textSink,
            CallSink = callSink,
            FirstCallNumber = firstCallNumber,
            ExternalCallBudget = externalCallBudget,
        };

        return runner.RunAsync(step, cancellationToken);
    }

    private string Instructions(BlueprintStrategy strategy, int externalCallBudget) =>
        prompts.Render(
            AgentNames.SolutionArchitect,
            new Dictionary<string, string>
            {
                ["max_choices"] = BlueprintVerifier.MaxChoices.ToString(CultureInfo.InvariantCulture),
                ["max_name_characters"] = BlueprintVerifier.MaxNameLength.ToString(CultureInfo.InvariantCulture),
                ["pool_tools"] = strategy == BlueprintStrategy.PreferPoolSkills ? PoolToolsText : NoPoolToolsText,
                ["open_layer_rule"] = strategy == BlueprintStrategy.PreferPoolSkills ? PoolOpenLayerRule : BestFitOpenLayerRule,
                ["skill_name_rule"] = strategy == BlueprintStrategy.PreferPoolSkills ? PoolSkillNameRule : BestFitSkillNameRule,
                ["max_description_characters"] = SystemContextVerifier.MaxDescriptionLength.ToString(CultureInfo.InvariantCulture),
                ["max_label_characters"] = SystemContextVerifier.MaxLabelLength.ToString(CultureInfo.InvariantCulture),
                ["max_relationships"] = SystemContextVerifier.MaxRelationships.ToString(CultureInfo.InvariantCulture),
                ["max_flows"] = SequenceFlowVerifier.MaxFlows.ToString(CultureInfo.InvariantCulture),
                ["max_steps_per_flow"] = SequenceFlowVerifier.MaxStepsPerFlow.ToString(CultureInfo.InvariantCulture),
                ["external_call_budget"] = externalCallBudget.ToString(CultureInfo.InvariantCulture),
                ["max_references_per_choice"] = MaxReferencesPerChoice.ToString(CultureInfo.InvariantCulture),
            });

    internal static string UserMessage(RequirementsDigest digest, IReadOnlyList<string> previousErrors)
    {
        string message = Block(DigestBlockName, JsonSerializer.Serialize(View(digest), AgentsJsonContext.Default.ArchitectDigest));

        return previousErrors.Count == 0
            ? message
            : message + Environment.NewLine + Block(ErrorsBlockName, JsonSerializer.Serialize(previousErrors.ToArray(), AgentsJsonContext.Default.StringArray));
    }

    /// <summary>The digest as plain data for a user message. The Task Decomposer reads the same view.</summary>
    internal static ArchitectDigest View(RequirementsDigest digest) =>
        new(
            [.. digest.Capabilities.Select(capability => new ArchitectCapability(capability.Name, capability.Statement))],
            [
                .. digest.Technologies.Select((technology, index) => new ArchitectTechnology(
                    TechnologyRefs.For(index),
                    technology.Technology,
                    technology.Stance.ToString(),
                    technology.Statement,
                    [.. technology.EvidenceIds.Select(id => id.Value)])),
            ],
            [.. digest.Evidence.Select(item => new ArchitectEvidence(item.Id.Value, item.Quote))]);

    private static string Block(string name, string json) =>
        $"<{name}>{Environment.NewLine}{json}{Environment.NewLine}</{name}>";
}
