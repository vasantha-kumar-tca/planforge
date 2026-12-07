using System.Diagnostics;
using System.Text.Json;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using ReqMapper.Agents.Abstractions.Streaming;

namespace ReqMapper.Agents.Agents;

/// <summary>
/// Runs one agent step: a Microsoft Agent Framework <see cref="ChatClientAgent"/> asked for structured output,
/// the answer read strictly into the step's record, and a bounded number of repair attempts when it cannot be.
/// </summary>
/// <remarks>
/// A model failure (an exception from the client) is not caught here; the caller owns what it means. Caller
/// cancellation propagates. When the step has a text sink and streamed fields, the answer is read as a stream and the
/// draft text of those fields goes to the sink as it is written; the answer itself is read exactly as without a sink.
/// A sink that throws is switched off for the rest of the step and never fails it. The runner never parses text with patterns: the answer is JSON that either
/// deserialises into the record or is repaired.
/// </remarks>
internal sealed partial class AgentStepRunner(IOptions<ReqMapperAgentsOptions> options, TimeProvider time, ILogger<AgentStepRunner> logger)
{
    public async Task<AgentStepResult<TOutput>> RunAsync<TOutput>(AgentStep<TOutput> step, CancellationToken cancellationToken)
        where TOutput : class
    {
        ArgumentNullException.ThrowIfNull(step);

        using Activity? activity = AgentTelemetry.Source.StartActivity(step.AgentName);

        ChatClientAgent agent = CreateAgent(step);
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
                return new AgentStepResult<TOutput>(output, Problem: null);
            }

            LogUnusableAnswer(step.AgentName, attempt, problem);
            conversation.AddRange(response.Messages);
            conversation.Add(new ChatMessage(ChatRole.User, RepairRequest(problem)));
        }

        activity?.SetStatus(ActivityStatusCode.Error, problem);
        return new AgentStepResult<TOutput>(Output: null, problem);
    }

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



    private static ChatClientAgent CreateAgent<TOutput>(AgentStep<TOutput> step)
        where TOutput : class =>
        new(
            step.ChatClient,
            new ChatClientAgentOptions
            {
                // A stable ID: workflow checkpoints can only resume against the same agent IDs.
                Id = step.AgentName,
                Name = step.AgentName,
                ChatOptions = new ChatOptions { Instructions = step.Instructions, Tools = [.. step.Tools] },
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

    [LoggerMessage(Level = LogLevel.Warning, Message = "Agent {AgentName} gave an unusable answer on attempt {Attempt}: {Problem}")]
    private partial void LogUnusableAnswer(string agentName, int attempt, string? problem);
}
