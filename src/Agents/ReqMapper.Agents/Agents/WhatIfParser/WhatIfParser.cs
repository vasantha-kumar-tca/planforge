using System.Globalization;
using System.Text.Json;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using ReqMapper.Agents.Abstractions;
using ReqMapper.Agents.Abstractions.WhatIf;
using ReqMapper.Agents.Prompts;

namespace ReqMapper.Agents.Agents.WhatIfParser;

/// <summary>
/// The library's implementation of <see cref="IWhatIfParser"/> (Facade): sends the user's sentence, the people
/// and the tasks to the <see cref="AgentNames.WhatIfParser"/> agent, and returns the changes only when
/// <see cref="WhatIfProposalVerifier"/> accepts the whole answer. The model reads; this code decides.
/// </summary>
public sealed partial class WhatIfParser : IWhatIfParser
{
    private readonly AgentChatClientResolver _resolver;
    private readonly AgentStepRunner _runner;
    private readonly PromptLibrary _prompts;
    private readonly IOptions<ReqMapperAgentsOptions> _options;
    private readonly ILogger<WhatIfParser> _logger;

    internal WhatIfParser(
        AgentChatClientResolver resolver,
        AgentStepRunner runner,
        PromptLibrary prompts,
        IOptions<ReqMapperAgentsOptions> options,
        ILogger<WhatIfParser> logger)
    {
        _resolver = resolver;
        _runner = runner;
        _prompts = prompts;
        _options = options;
        _logger = logger;
    }

    /// <inheritdoc />
    /// <remarks>
    /// A model failure, including an endpoint timeout the caller did not ask for, is
    /// <see cref="WhatIfParseOutcome.LlmUnavailable"/>. Only the caller's own cancellation propagates.
    /// </remarks>
    public async Task<WhatIfParse> ParseAsync(WhatIfParseRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        IChatClient? client = _resolver.Resolve(AgentNames.WhatIfParser);
        if (client is null)
        {
            return Outcome(WhatIfParseOutcome.LlmNotConfigured);
        }

        int maxChanges = _options.Value.MaxWhatIfChanges;
        AgentStep<WhatIfProposal> step = new(
            AgentNames.WhatIfParser,
            client,
            _prompts.Render(AgentNames.WhatIfParser, new Dictionary<string, string> { ["max_changes"] = maxChanges.ToString(CultureInfo.InvariantCulture) }),
            UserMessage(request),
            AgentsJsonContext.Default.WhatIfProposal);

        AgentStepResult<WhatIfProposal> result;
        try
        {
            result = await _runner.RunAsync(step, cancellationToken);
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            LogModelFailed(exception);
            return Outcome(WhatIfParseOutcome.LlmUnavailable);
        }

        WhatIfParse? verified = result.Output is { } proposal
            ? WhatIfProposalVerifier.Verify(proposal, request.Tasks, maxChanges)
            : null;

        return verified ?? Outcome(WhatIfParseOutcome.InvalidModelResponse);
    }

    /// <summary>
    /// The untrusted message, people and tasks as JSON in three delimited blocks. JSON escaping removes line breaks,
    /// quotes and angle brackets, so none of them can close a block or start a new line of instructions.
    /// </summary>
    private static string UserMessage(WhatIfParseRequest request) =>
        string.Join(
            Environment.NewLine,
            Block("message", JsonSerializer.Serialize(request.Message, AgentsJsonContext.Default.String)),
            Block("people", JsonSerializer.Serialize(request.PeopleNames.ToArray(), AgentsJsonContext.Default.StringArray)),
            Block("tasks", JsonSerializer.Serialize(request.Tasks.ToArray(), AgentsJsonContext.Default.WhatIfTaskRefArray)));

    private static string Block(string name, string json) => $"<{name}>{Environment.NewLine}{json}{Environment.NewLine}</{name}>";

    private static WhatIfParse Outcome(WhatIfParseOutcome outcome) => new(outcome, [], HasUnrecognisedText: false);

    [LoggerMessage(Level = LogLevel.Warning, Message = "The model call for a What-If message failed.")]
    private partial void LogModelFailed(Exception exception);
}
