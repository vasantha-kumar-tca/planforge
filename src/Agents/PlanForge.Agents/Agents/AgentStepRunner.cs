using System.Diagnostics;
using System.Text.Json;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using PlanForge.Agents.Abstractions;
using PlanForge.Agents.Abstractions.ExternalTools;
using PlanForge.Agents.Abstractions.Streaming;
using PlanForge.Agents.ExternalTools;

namespace PlanForge.Agents.Agents;

/// <summary>
/// Runs one agent step: a Microsoft Agent Framework <see cref="ChatClientAgent"/> asked for structured output,
/// the answer read strictly into the step's record, and a bounded number of repair attempts when it cannot be.
/// </summary>
/// <remarks>
/// An agent that accepts external tools (<c>AgentCatalog</c>) also gets the tools of the host's <see cref="IExternalToolSource"/>, each
/// behind an <see cref="ExternalToolGuard"/>, for this step only; the set is disposed when the step ends, however it ends.
/// A model failure (an exception from the client) is not caught here; the caller owns what it means. Caller
/// cancellation propagates. When the step has a text sink and streamed fields, the answer is read as a stream and the
/// draft text of those fields goes to the sink as it is written; the answer itself is read exactly as without a sink.
/// A sink that throws is switched off for the rest of the step and never fails it. The runner never parses text with patterns: the answer is JSON that either
/// deserialises into the record or is repaired.
/// </remarks>
internal sealed partial class AgentStepRunner(
    IOptions<PlanForgeAgentsOptions> options,
    IExternalToolSource externalTools,
    TimeProvider time,
    ILoggerFactory loggerFactory,
    ILogger<AgentStepRunner> logger)
{
    /// <summary>A fixed description for a failed span: the real problem can quote the model's answer.</summary>
    private const string UnusableAnswerDescription = "Unusable answer";

    private enum StepOutcome
    {
        Valid,
        Repaired,
        Unusable,
    }

    public async Task<AgentStepResult<TOutput>> RunAsync<TOutput>(AgentStep<TOutput> step, CancellationToken cancellationToken)
        where TOutput : class
    {
        ArgumentNullException.ThrowIfNull(step);

        using Activity? activity = AgentTelemetry.Source.StartActivity(step.AgentName);
        activity?.SetTag("gen_ai.agent.name", step.AgentName);

        await using ExternalToolSet externalToolSet = await GetExternalToolsAsync(step.AgentName, cancellationToken);
        ExternalToolCallLedger ledger = new(step.ExternalCallBudget ?? options.Value.ExternalTools.MaxCallsPerStep, step.FirstCallNumber);
        ChatClientAgent agent = CreateAgent(step, [.. step.Tools, .. Guard(externalToolSet, step, ledger)]);
        AgentRunOptions runOptions = new() { ResponseFormat = ResponseFormatFor(step) };
        List<ChatMessage> conversation = [new ChatMessage(ChatRole.User, step.UserMessage)];
        string? problem = null;

        for (int attempt = 0; attempt <= options.Value.MaxRepairAttempts; attempt++)
        {
            AgentResponse response = step.TextSink is { } sink && step.StreamedFields.Count > 0
                ? await RunStreamingAsync(agent, step, sink, attempt + 1, conversation, runOptions, cancellationToken)
                : await agent.RunAsync(conversation, session: null, runOptions, cancellationToken);

            (TOutput? output, problem) = Read(response.Text, step);
            if (output is not null)
            {
                RecordOutcome(activity, attempt + 1, attempt == 0 ? StepOutcome.Valid : StepOutcome.Repaired);

                return Finish(new AgentStepResult<TOutput>(output, Problem: null), step, externalToolSet, ledger);
            }

            LogUnusableAnswer(step.AgentName, attempt);
            LogUnusableAnswerProblem(step.AgentName, attempt, problem);
            conversation.AddRange(response.Messages);
            conversation.Add(new ChatMessage(ChatRole.User, RepairRequest(problem)));
        }

        RecordOutcome(activity, options.Value.MaxRepairAttempts + 1, StepOutcome.Unusable);
        activity?.SetStatus(ActivityStatusCode.Error, UnusableAnswerDescription);
        return Finish(new AgentStepResult<TOutput>(Output: null, problem), step, externalToolSet, ledger);
    }

    /// <summary>Tags the span with the attempts used and how the step ended; never with the model's text.</summary>
    private static void RecordOutcome(Activity? activity, int attempts, StepOutcome outcome)
    {
        activity?.SetTag("planforge.attempts", attempts);
        activity?.SetTag("planforge.step.outcome", outcome.ToString());
    }

    private static AgentStepResult<TOutput> Finish<TOutput>(AgentStepResult<TOutput> result, AgentStep<TOutput> step, ExternalToolSet set, ExternalToolCallLedger ledger)
        where TOutput : class =>
        result with
        {
            ExternalCalls = ledger.Calls,
            ExternalToolsUnavailable = Unavailable(set, ledger),
            Usage = ExternalToolUsageBuilder.Build(step.AgentName, set, ledger.Calls),
        };

    /// <summary>Asks the host for external tools only when the agent may have them; any other agent never reaches the source.</summary>
    private Task<ExternalToolSet> GetExternalToolsAsync(string agentName, CancellationToken cancellationToken) =>
        AgentCatalog.All.Any(agent => agent.Name == agentName && agent.AcceptsExternalTools)
            ? externalTools.GetToolsAsync(agentName, cancellationToken)
            : Task.FromResult(ExternalToolSet.Empty);

    /// <summary>Wraps each external tool in a guard over the step's ledger. A name that repeats another tool's fails the step at once, because the model could not tell them apart.</summary>
    private List<ExternalToolGuard> Guard<TOutput>(ExternalToolSet set, AgentStep<TOutput> step, ExternalToolCallLedger ledger)
        where TOutput : class
    {
        ILogger guardLogger = loggerFactory.CreateLogger<ExternalToolGuard>();
        ExternalCallReporter reporter = new(step.CallSink, guardLogger);
        List<ExternalToolGuard> guards = [.. set.Tools.Select(tool => new ExternalToolGuard(tool, step.AgentName, ledger, reporter, options.Value.ExternalTools, time, guardLogger))];

        string[] names = [.. step.Tools.Select(tool => tool.Name), .. guards.Select(guard => guard.Name)];
        string? clash = names.GroupBy(name => name, StringComparer.Ordinal).FirstOrDefault(group => group.Count() > 1)?.Key;

        return clash is null
            ? guards
            : throw new InvalidOperationException($"The tool name '{clash}' is used twice in the step of agent {step.AgentName}.");
    }

    private static bool Unavailable(ExternalToolSet set, ExternalToolCallLedger ledger) =>
        set.UnavailableSources.Count > 0 || ledger.AnyFailed;

    private async Task<AgentResponse> RunStreamingAsync<TOutput>(
        ChatClientAgent agent,
        AgentStep<TOutput> step,
        IAgentTextSink sink,
        int attempt,
        List<ChatMessage> conversation,
        AgentRunOptions runOptions,
        CancellationToken cancellationToken)
        where TOutput : class
    {
        AgentTextStreamer? streamer = new(step.AgentName, attempt, step.StreamedFields, sink, time, options.Value.StreamedTextInterval);
        List<AgentResponseUpdate> updates = [];

        await foreach (AgentResponseUpdate update in agent.RunStreamingAsync(conversation, session: null, runOptions, cancellationToken))
        {
            updates.Add(update);
            streamer = await ReadAsync(streamer, step.AgentName, update, cancellationToken);
        }

        await FlushAsync(streamer, step.AgentName, cancellationToken);

        return updates.ToAgentResponse();
    }

    /// <summary>Feeds one update to the streamer. Returns <see langword="null"/> once the sink has failed, so the rest of the step streams nothing.</summary>
    private async Task<AgentTextStreamer?> ReadAsync(AgentTextStreamer? streamer, string agentName, AgentResponseUpdate update, CancellationToken cancellationToken)
    {
        if (streamer is null)
        {
            return null;
        }

        try
        {
            if (update.Contents.Any(content => content is FunctionCallContent or FunctionResultContent))
            {
                streamer.Restart();
            }

            await streamer.FeedAsync(update.Text, cancellationToken);

            return streamer;
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            LogTextSinkFailed(exception, agentName);

            return null;
        }
    }

    private async Task FlushAsync(AgentTextStreamer? streamer, string agentName, CancellationToken cancellationToken)
    {
        if (streamer is null)
        {
            return;
        }

        try
        {
            await streamer.FlushAsync(cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            LogTextSinkFailed(exception, agentName);
        }
    }

    private static ChatClientAgent CreateAgent<TOutput>(AgentStep<TOutput> step, IReadOnlyList<AITool> tools)
        where TOutput : class =>
        new(
            step.ChatClient,
            new ChatClientAgentOptions
            {
                // A stable ID: workflow checkpoints can only resume against the same agent IDs.
                Id = step.AgentName,
                Name = step.AgentName,
                ChatOptions = new ChatOptions { Instructions = step.Instructions, Tools = [.. tools] },
            });

    private static ChatResponseFormatJson ResponseFormatFor<TOutput>(AgentStep<TOutput> step)
        where TOutput : class =>
        ChatResponseFormat.ForJsonSchema(
            AIJsonUtilities.CreateJsonSchema(typeof(TOutput), serializerOptions: step.OutputType.Options),
            schemaName: typeof(TOutput).Name);

    private static (TOutput? Output, string? Problem) Read<TOutput>(string text, AgentStep<TOutput> step)
        where TOutput : class
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return (null, "The answer was empty.");
        }

        try
        {
            TOutput? output = JsonSerializer.Deserialize(text, step.OutputType);

            return output is null ? (null, "The answer was JSON null.") : (output, null);
        }
        catch (JsonException exception)
        {
            return (null, $"The answer did not match the required JSON schema: {exception.Message}");
        }
    }

    private static string RepairRequest(string? problem) =>
        $"Your previous answer could not be used. {problem} "
        + "Answer again with only a single JSON value that matches the required schema.";

    [LoggerMessage(Level = LogLevel.Warning, Message = "The text sink failed while agent {AgentName} wrote; its draft text stops for this step.")]
    private partial void LogTextSinkFailed(Exception exception, string agentName);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Agent {AgentName} gave an unusable answer on attempt {Attempt}.")]
    private partial void LogUnusableAnswer(string agentName, int attempt);

    // The problem text can quote the model's answer, so it stays at Debug and out of exported logs.
    [LoggerMessage(Level = LogLevel.Debug, Message = "Agent {AgentName} attempt {Attempt} problem: {Problem}")]
    private partial void LogUnusableAnswerProblem(string agentName, int attempt, string? problem);
}
