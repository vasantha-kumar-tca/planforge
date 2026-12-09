using System.Globalization;
using System.Text.Json;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using ReqMapper.Agents.Abstractions;
using ReqMapper.Agents.Abstractions.SwapSuggestions;
using ReqMapper.Agents.Blueprint;
using ReqMapper.Agents.Prompts;

namespace ReqMapper.Agents.Agents.SwapSuggester;

/// <summary>
/// The library's implementation of <see cref="ISwapSuggester"/> (Facade): sends the layer, the blueprint, the pool's
/// skill names and the conversation to the <see cref="AgentNames.SwapSuggester"/> agent, then returns only what
/// <see cref="SwapSuggestionPolicy"/> keeps, with holder counts that C# computed. The model proposes; this code decides.
/// </summary>
public sealed partial class SwapSuggester : ISwapSuggester
{
    private readonly AgentChatClientResolver _resolver;
    private readonly AgentStepRunner _runner;
    private readonly PromptLibrary _prompts;
    private readonly PoolSkillIndexFactory _poolFactory;
    private readonly IOptions<ReqMapperAgentsOptions> _options;
    private readonly ILogger<SwapSuggester> _logger;

    internal SwapSuggester(
        AgentChatClientResolver resolver,
        AgentStepRunner runner,
        PromptLibrary prompts,
        PoolSkillIndexFactory poolFactory,
        IOptions<ReqMapperAgentsOptions> options,
        ILogger<SwapSuggester> logger)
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
    /// <see cref="SwapSuggestionOutcome.LlmUnavailable"/>. Only the caller's own cancellation propagates.
    /// </remarks>
    public async Task<SwapSuggestions> SuggestAsync(SwapSuggestionRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        IChatClient? client = _resolver.Resolve(AgentNames.SwapSuggester);
        if (client is null)
        {
            return Outcome(SwapSuggestionOutcome.LlmNotConfigured);
        }

        PoolSkillIndex pool = await _poolFactory.CreateAsync(cancellationToken);
        AgentStep<SwapProposal> step = new(
            AgentNames.SwapSuggester,
            client,
            Instructions(),
            UserMessage(request, pool, _options.Value.SwapSuggester.MaxPoolSkillNames),
            AgentsJsonContext.Default.SwapProposal);

        AgentStepResult<SwapProposal> result;
        try
        {
            result = await _runner.RunAsync(step, cancellationToken);
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            LogModelFailed(exception);
            return Outcome(SwapSuggestionOutcome.LlmUnavailable);
        }

        if (result.Output is not { } proposal)
        {
            return Outcome(SwapSuggestionOutcome.InvalidModelResponse);
        }

        SwapPolicyResult cleaned = SwapSuggestionPolicy.Apply(proposal, request.CurrentTechnology, pool);
        LogSuggestionsCleaned(cleaned.Kept.Count, cleaned.DroppedCount);

        return new SwapSuggestions(SwapSuggestionOutcome.Completed, cleaned.Kept);
    }

    private string Instructions() =>
        _prompts.Render(
            AgentNames.SwapSuggester,
            new Dictionary<string, string>
            {
                ["max_suggestions"] = SwapSuggestionLimits.MaxSuggestions.ToString(CultureInfo.InvariantCulture),
                ["max_name_characters"] = SwapSuggestionLimits.MaxNameLength.ToString(CultureInfo.InvariantCulture),
                ["max_reason_characters"] = SwapSuggestionLimits.MaxReasonLength.ToString(CultureInfo.InvariantCulture),
            });

    /// <summary>
    /// The untrusted texts as JSON in delimited blocks. JSON escaping removes line breaks, quotes and angle brackets, so
    /// no text can close a block or start a new line of instructions. No requirements document is sent.
    /// </summary>
    private static string UserMessage(SwapSuggestionRequest request, PoolSkillIndex pool, int maxPoolSkillNames) =>
        string.Join(
            Environment.NewLine,
            Block("layer", JsonSerializer.Serialize(request.Layer, AgentsJsonContext.Default.String)),
            Block("current_choice", JsonSerializer.Serialize(new SwapCurrentChoice(request.CurrentTechnology, request.CurrentSkillName), AgentsJsonContext.Default.SwapCurrentChoice)),
            Block("blueprint", JsonSerializer.Serialize(request.OtherChoices.ToArray(), AgentsJsonContext.Default.BlueprintLayerChoiceArray)),
            Block("mandated", JsonSerializer.Serialize(request.MandatedTechnologies.ToArray(), AgentsJsonContext.Default.StringArray)),
            Block("pool_skills", JsonSerializer.Serialize(PoolSkillNames(pool, maxPoolSkillNames), AgentsJsonContext.Default.StringArray)),
            Block("conversation", JsonSerializer.Serialize(request.EarlierTurns.ToArray(), AgentsJsonContext.Default.SwapChatTurnArray)),
            Block("message", JsonSerializer.Serialize(request.Message, AgentsJsonContext.Default.String)));

    /// <summary>The pool's skill names, most held first and then alphabetically, limited to the configured count.</summary>
    private static string[] PoolSkillNames(PoolSkillIndex pool, int maxPoolSkillNames) =>
    [
        .. pool.Skills()
            .OrderByDescending(skill => skill.HolderCount)
            .ThenBy(skill => skill.SkillDisplayName, StringComparer.OrdinalIgnoreCase)
            .Take(maxPoolSkillNames)
            .Select(skill => skill.SkillDisplayName),
    ];

    private static string Block(string name, string json) => $"<{name}>{Environment.NewLine}{json}{Environment.NewLine}</{name}>";

    private static SwapSuggestions Outcome(SwapSuggestionOutcome outcome) => new(outcome, []);

    [LoggerMessage(Level = LogLevel.Warning, Message = "The model call for swap suggestions failed.")]
    private partial void LogModelFailed(Exception exception);

    [LoggerMessage(Level = LogLevel.Information, Message = "Swap suggestions cleaned: {KeptCount} kept, {DroppedCount} dropped.")]
    private partial void LogSuggestionsCleaned(int keptCount, int droppedCount);
}
