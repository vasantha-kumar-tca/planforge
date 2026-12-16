using System.Text.Json;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using PlanForge.Agents.Abstractions;
using PlanForge.Agents.Abstractions.Matching;
using PlanForge.Agents.Abstractions.SkillAliases;
using PlanForge.Agents.Prompts;

namespace PlanForge.Agents.Agents.SkillAliasSuggester;

/// <summary>
/// The library's implementation of <see cref="ISkillAliasSuggester"/> (Facade): picks the skills to consider,
/// asks the <see cref="AgentNames.SkillAliasSuggester"/> agent for groups, and returns only what
/// <see cref="AliasProposalVerifier"/> accepts. The model proposes; this code decides.
/// </summary>
public sealed partial class SkillAliasSuggester : ISkillAliasSuggester
{
    private const int MinimumSkillsToCompare = 2;

    private readonly AgentChatClientResolver _resolver;
    private readonly AgentStepRunner _runner;
    private readonly PromptLibrary _prompts;
    private readonly AliasProposalVerifier _verifier;
    private readonly ISkillNameNormaliser _normaliser;
    private readonly IOptions<PlanForgeAgentsOptions> _options;
    private readonly ILogger<SkillAliasSuggester> _logger;

    internal SkillAliasSuggester(
        AgentChatClientResolver resolver,
        AgentStepRunner runner,
        PromptLibrary prompts,
        AliasProposalVerifier verifier,
        ISkillNameNormaliser normaliser,
        IOptions<PlanForgeAgentsOptions> options,
        ILogger<SkillAliasSuggester> logger)
    {
        _resolver = resolver;
        _runner = runner;
        _prompts = prompts;
        _verifier = verifier;
        _normaliser = normaliser;
        _options = options;
        _logger = logger;
    }

    /// <inheritdoc />
    /// <remarks>
    /// A model failure, including an endpoint timeout (a <see cref="TaskCanceledException"/> the caller did not
    /// ask for), is <see cref="AliasSuggestionOutcome.LlmUnavailable"/>. Only the caller's own cancellation propagates.
    /// </remarks>
    public async Task<AliasSuggestions> SuggestAsync(AliasSuggestionRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        string[] names = SelectNamesToConsider(request.SkillNames);
        if (names.Length < MinimumSkillsToCompare)
        {
            return Outcome(AliasSuggestionOutcome.Completed, submittedSkillCount: 0);
        }

        IChatClient? client = _resolver.Resolve(AgentNames.SkillAliasSuggester);
        if (client is null)
        {
            return Outcome(AliasSuggestionOutcome.LlmNotConfigured, submittedSkillCount: 0);
        }

        AgentStep<AliasProposal> step = new(
            AgentNames.SkillAliasSuggester,
            client,
            _prompts.Render(AgentNames.SkillAliasSuggester, new Dictionary<string, string> { ["skill_count"] = names.Length.ToString(System.Globalization.CultureInfo.InvariantCulture) }),
            SkillsBlock(names),
            AgentsJsonContext.Default.AliasProposal);

        AgentStepResult<AliasProposal> result;
        try
        {
            result = await _runner.RunAsync(step, cancellationToken);
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            LogModelFailed(exception);
            return Outcome(AliasSuggestionOutcome.LlmUnavailable, names.Length);
        }

        return result.Output is { } proposal
            ? _verifier.Verify(proposal, names)
            : Outcome(AliasSuggestionOutcome.InvalidModelResponse, names.Length);
    }

    /// <summary>
    /// The names to send: trimmed, without blanks or names that are the same skill under the host's
    /// normalisation, in request order, limited to <see cref="PlanForgeAgentsOptions.MaxSuggestionInputSkills"/>.
    /// </summary>
    private string[] SelectNamesToConsider(IReadOnlyList<string> requested)
    {
        HashSet<string> seenKeys = new(StringComparer.Ordinal);

        return
        [
            .. requested
                .Select(name => name.Trim())
                .Where(name => name.Length > 0 && seenKeys.Add(_normaliser.ToKey(name)))
                .Take(_options.Value.MaxSuggestionInputSkills),
        ];
    }

    /// <summary>
    /// The untrusted names as a JSON array in a delimited block. JSON escaping removes line breaks, quotes and
    /// angle brackets from every name, so a name cannot close the block or start a new line of instructions.
    /// </summary>
    private static string SkillsBlock(string[] names) =>
        $"<skills>{Environment.NewLine}{JsonSerializer.Serialize(names, AgentsJsonContext.Default.StringArray)}{Environment.NewLine}</skills>";

    private static AliasSuggestions Outcome(AliasSuggestionOutcome outcome, int submittedSkillCount) =>
        new(outcome, [], DiscardedGroupCount: 0, submittedSkillCount);

    [LoggerMessage(Level = LogLevel.Warning, Message = "The model call for alias suggestions failed.")]
    private partial void LogModelFailed(Exception exception);
}
