using System.Diagnostics;
using System.Text.Json;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace ReqMapper.Agents.Agents;

/// <summary>
/// Runs one agent step: a Microsoft Agent Framework <see cref="ChatClientAgent"/> asked for structured output,
/// the answer read strictly into the step's record, and a bounded number of repair attempts when it cannot be.
/// </summary>
/// <remarks>
/// A model failure (an exception from the client) is not caught here; the caller owns what it means. Caller
/// cancellation propagates. The runner never parses text with patterns: the answer is JSON that either
/// deserialises into the record or is repaired.
/// </remarks>
internal sealed partial class AgentStepRunner(IOptions<ReqMapperAgentsOptions> options, ILogger<AgentStepRunner> logger)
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
            AgentResponse response = await agent.RunAsync(conversation, session: null, runOptions, cancellationToken);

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

    [LoggerMessage(Level = LogLevel.Warning, Message = "Agent {AgentName} gave an unusable answer on attempt {Attempt}: {Problem}")]
    private partial void LogUnusableAnswer(string agentName, int attempt, string? problem);
}
