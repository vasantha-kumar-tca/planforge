using System.Globalization;
using System.Text.Json;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using PlanForge.Agents.Abstractions;
using PlanForge.Agents.Abstractions.BlueprintDiscussion;
using PlanForge.Agents.Abstractions.Planning;
using PlanForge.Agents.Blueprint;
using PlanForge.Agents.Prompts;

namespace PlanForge.Agents.Agents.BlueprintAdvisor;

/// <summary>
/// The library's implementation of <see cref="IBlueprintAdvisor"/> (Facade): sends the blueprint, the pool's skill names,
/// the conversation and the message to the <see cref="AgentNames.BlueprintAdvisor"/> agent, then returns the answer and only
/// the changes <see cref="BlueprintAdvicePolicy"/> keeps, with holder counts and tags that C# computed. The agent gets no tools.
/// </summary>
public sealed partial class BlueprintAdvisor : IBlueprintAdvisor
{
    private readonly AgentChatClientResolver _resolver;
    private readonly AgentStepRunner _runner;
    private readonly PromptLibrary _prompts;
    private readonly PoolSkillIndexFactory _poolFactory;
    private readonly IOptions<PlanForgeAgentsOptions> _options;
    private readonly ILogger<BlueprintAdvisor> _logger;

    internal BlueprintAdvisor(
        AgentChatClientResolver resolver,
        AgentStepRunner runner,
        PromptLibrary prompts,
        PoolSkillIndexFactory poolFactory,
        IOptions<PlanForgeAgentsOptions> options,
        ILogger<BlueprintAdvisor> logger)
    {
        _resolver = resolver;
        _runner = runner;
        _prompts = prompts;
        _poolFactory = poolFactory;
        _options = options;
        _logger = logger;
    }

    /// <inheritdoc />
    /// <remarks>
    /// A model failure, including an endpoint timeout the caller did not ask for, is
    /// <see cref="BlueprintAdviceOutcome.LlmUnavailable"/>. Only the caller's own cancellation propagates.
    /// </remarks>
    public async Task<BlueprintAdvice> DiscussAsync(BlueprintDiscussionRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        IChatClient? client = _resolver.Resolve(AgentNames.BlueprintAdvisor);
        if (client is null)
        {
            return Outcome(BlueprintAdviceOutcome.LlmNotConfigured);
        }

        PoolSkillIndex pool = await _poolFactory.CreateAsync(request.Scope, cancellationToken);
        AgentStep<BlueprintAdviceProposal> step = new(
            AgentNames.BlueprintAdvisor,
            client,
            Instructions(),
            UserMessage(request, pool, _options.Value.BlueprintAdvisor),
            AgentsJsonContext.Default.BlueprintAdviceProposal);

        AgentStepResult<BlueprintAdviceProposal> result;
        try
        {
            result = await _runner.RunAsync(step, cancellationToken);
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            LogModelFailed(exception);
            return Outcome(BlueprintAdviceOutcome.LlmUnavailable);
        }

        BlueprintAdvicePolicyResult cleaned = BlueprintAdvicePolicy.Apply(result.Output, request.Choices, pool);
        LogAdviceCleaned(cleaned.Advice.Changes.Count, cleaned.DroppedCount, cleaned.Advice.MandatedLayersLeftOut.Count);

        return cleaned.Advice;
    }

    private string Instructions() =>
        _prompts.Render(
            AgentNames.BlueprintAdvisor,
            new Dictionary<string, string>
            {
                ["max_changes"] = BlueprintAdviceLimits.MaxChanges.ToString(CultureInfo.InvariantCulture),
                ["max_name_characters"] = BlueprintAdviceLimits.MaxNameLength.ToString(CultureInfo.InvariantCulture),
                ["max_reason_characters"] = BlueprintAdviceLimits.MaxReasonLength.ToString(CultureInfo.InvariantCulture),
            });

    /// <summary>The untrusted texts as JSON in delimited blocks (<see cref="PromptBlocks"/>). No requirements document is sent, only the verified quotes behind each choice.</summary>
    private static string UserMessage(BlueprintDiscussionRequest request, PoolSkillIndex pool, BlueprintAdvisorOptions options) =>
        string.Join(
            Environment.NewLine,
            PromptBlocks.Json("blueprint", JsonSerializer.Serialize(Views(request.Choices, options.MaxEvidenceQuotesPerChoice), AgentsJsonContext.Default.AdvisorChoiceViewArray)),
            PromptBlocks.Json("mandated_layers", JsonSerializer.Serialize(MandatedLayers(request.Choices), AgentsJsonContext.Default.StringArray)),
            PromptBlocks.Json("pool_skills", JsonSerializer.Serialize(pool.MostHeldSkillNames(options.MaxPoolSkillNames), AgentsJsonContext.Default.StringArray)),
            PromptBlocks.Json("conversation", JsonSerializer.Serialize(request.EarlierTurns.ToArray(), AgentsJsonContext.Default.BlueprintDiscussionTurnArray)),
            PromptBlocks.Json("message", JsonSerializer.Serialize(request.Message, AgentsJsonContext.Default.String)));

    private static AdvisorChoiceView[] Views(IReadOnlyList<DiscussedChoice> choices, int maxQuotes) =>
    [
        .. choices.Select(choice => new AdvisorChoiceView(
            choice.Layer,
            choice.Technology,
            choice.SkillName,
            choice.Origin.ToString(),
            choice.PotentialGap,
            choice.Rationale,
            [.. choice.EvidenceQuotes.Take(maxQuotes)],
            choice.PendingSwap is { } pending ? new AdvisorPendingView(pending.Technology, pending.SkillName) : null)),
    ];

    private static string[] MandatedLayers(IReadOnlyList<DiscussedChoice> choices) =>
        [.. choices.Where(choice => choice.Origin == OriginTag.Mandated).Select(choice => choice.Layer)];

    private static BlueprintAdvice Outcome(BlueprintAdviceOutcome outcome) => new(outcome, string.Empty, [], []);

    [LoggerMessage(Level = LogLevel.Warning, Message = "The model call for the blueprint discussion failed.")]
    private partial void LogModelFailed(Exception exception);

    [LoggerMessage(Level = LogLevel.Information, Message = "Blueprint advice cleaned: {KeptCount} changes kept, {DroppedCount} dropped, {LeftOutCount} mandated layers left out.")]
    private partial void LogAdviceCleaned(int keptCount, int droppedCount, int leftOutCount);
}
