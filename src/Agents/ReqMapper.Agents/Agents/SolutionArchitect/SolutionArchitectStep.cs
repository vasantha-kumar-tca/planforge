using System.Globalization;
using System.Text.Json;
using Microsoft.Extensions.AI;
using ReqMapper.Agents.Abstractions;
using ReqMapper.Agents.Abstractions.Planning;
using ReqMapper.Agents.Abstractions.Streaming;
using ReqMapper.Agents.Blueprint;
using ReqMapper.Agents.Prompts;
using ReqMapper.Agents.Tools;

namespace ReqMapper.Agents.Agents.SolutionArchitect;

/// <summary>
/// Builds the Solution Architect's model call and runs it through <see cref="AgentStepRunner"/>. The system prompt
/// carries no document text. The digest travels as JSON inside a delimited block of the user message; JSON escaping
/// keeps a quote from closing the block. The agent gets the two pool tools, and nothing else.
/// </summary>
internal sealed class SolutionArchitectStep(PromptLibrary prompts, AgentStepRunner runner)
{
    private const string DigestBlockName = "requirements_digest";
    private const string ErrorsBlockName = "verification_errors";

    /// <summary>The readable fields of a choice that stream as draft text: the layer, the technology and the rationale.</summary>
    private static readonly string[] _streamedFields = ["choices.layer", "choices.technology", "choices.rationale"];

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

        AgentStep<BlueprintProposal> step = new(
            AgentNames.SolutionArchitect,
            client,
            Instructions(),
            UserMessage(digest, previousErrors),
            AgentsJsonContext.Default.BlueprintProposal)
        {
            Tools = [ListPoolSkillsTool.Create(pool), CountSkillHoldersTool.Create(pool)],
            StreamedFields = _streamedFields,
            TextSink = textSink,
            CallSink = callSink,
            FirstCallNumber = firstCallNumber,
        };

        return runner.RunAsync(step, cancellationToken);
    }

    private string Instructions() =>
        prompts.Render(
            AgentNames.SolutionArchitect,
            new Dictionary<string, string>
            {
                ["max_choices"] = BlueprintVerifier.MaxChoices.ToString(CultureInfo.InvariantCulture),
                ["max_name_characters"] = BlueprintVerifier.MaxNameLength.ToString(CultureInfo.InvariantCulture),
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
