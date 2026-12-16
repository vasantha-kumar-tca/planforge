using System.Diagnostics;
using System.Runtime.CompilerServices;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;

namespace PlanForge.Infrastructure.Ai.Middleware;

/// <summary>
/// One agent's model chain (ADR 0010, Chain of Responsibility): tries the primary profile, then each fallback,
/// moving on only for transient failures and blank content. A wrong key or a bad request (401, 403, any other
/// 4xx) and caller cancellation propagate at once, so a mistake is fixed and not hidden.
/// </summary>
/// <remarks>
/// The SDK's retry policy has already retried transient HTTP failures on the same endpoint when one surfaces here.
/// This client adds the one retry the SDK cannot see: blank content in a successful response, retried on the
/// same endpoint up to <paramref name="maxBlankRetriesPerEndpoint"/> times with its own counter.
/// Streaming follows the same rules until the first meaningful update (text that is not whitespace, or a function
/// call): earlier updates, such as a role-only first chunk, are held back and a stream that ends without a
/// meaningful update is blank, retried and then moved on like a blank response. After the first meaningful update
/// the held updates are delivered in order, the endpoint is committed to, and a later failure reaches the caller.
/// </remarks>
internal sealed class FallbackChatClient(
    string routeName,
    string agentName,
    IReadOnlyList<LlmChainEntry> chain,
    int maxBlankRetriesPerEndpoint,
    ILogger<FallbackChatClient> logger) : IChatClient
{
    public const string AgentNameTag = "gen_ai.agent.name";
    public const string RequestModelTag = "gen_ai.request.model";
    public const string ProfileTag = "planforge.llm.profile";
    public const string EndpointTag = "planforge.llm.endpoint";
    public const string ModelTag = "planforge.llm.model";
    public const string ChainTag = "planforge.llm.chain";

    private int MaxAttempts => maxBlankRetriesPerEndpoint + 1;

    public async Task<ChatResponse> GetResponseAsync(
        IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(messages);

        TagCallingAgent();
        Exception? lastError = null;

        foreach (LlmChainEntry entry in EntriesFor(options))
        {
            for (int attempt = 1; attempt <= MaxAttempts; attempt++)
            {
                ChatResponse response;
                try
                {
                    response = await entry.Client.GetResponseAsync(messages, options, cancellationToken);
                }
                catch (AggregateException error) when (cancellationToken.IsCancellationRequested)
                {
                    throw CallerCancelled(error, cancellationToken);
                }
                catch (Exception error) when (TransientFailure(error, cancellationToken) is { } failure)
                {
                    LogTransientFailure(entry, failure, attempt);
                    lastError = error;
                    break;
                }

                if (!IsBlank(response))
                {
                    TagAnsweringEndpoint(entry, attempt);
                    return response;
                }

                LlmLog.BlankContent(logger, agentName, entry.ProfileName, entry.EndpointName, entry.Model, attempt, MaxAttempts);
                lastError = attempt == MaxAttempts ? LlmChainException.BlankContent(agentName, entry.ProfileName) : lastError;
            }
        }

        throw lastError ?? LlmChainException.NoToolCallingEndpoint(agentName);
    }

    public async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
        IEnumerable<ChatMessage> messages, ChatOptions? options = null, [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(messages);

        TagCallingAgent();
        Exception? lastError = null;

        foreach (LlmChainEntry entry in EntriesFor(options))
        {
            for (int attempt = 1; attempt <= MaxAttempts; attempt++)
            {
                await using IAsyncEnumerator<ChatResponseUpdate> updates =
                    entry.Client.GetStreamingResponseAsync(messages, options, cancellationToken).GetAsyncEnumerator(cancellationToken);

                // Updates are held back until one is meaningful: until then the caller has seen nothing, so the
                // chain can still move on. Role-only chunks with empty text are held back too.
                List<ChatResponseUpdate> held = [];
                bool meaningful = false;
                bool failedTransiently = false;
                try
                {
                    while (!meaningful && await updates.MoveNextAsync())
                    {
                        held.Add(updates.Current);
                        meaningful = IsMeaningful(updates.Current);
                    }
                }
                catch (AggregateException error) when (cancellationToken.IsCancellationRequested)
                {
                    throw CallerCancelled(error, cancellationToken);
                }
                catch (Exception error) when (TransientFailure(error, cancellationToken) is { } failure)
                {
                    LogTransientFailure(entry, failure, attempt);
                    lastError = error;
                    failedTransiently = true;
                }

                if (failedTransiently)
                {
                    break;
                }

                if (!meaningful)
                {
                    LlmLog.BlankContent(logger, agentName, entry.ProfileName, entry.EndpointName, entry.Model, attempt, MaxAttempts);
                    lastError = attempt == MaxAttempts ? LlmChainException.BlankContent(agentName, entry.ProfileName) : lastError;
                    continue;
                }

                TagAnsweringEndpoint(entry, attempt);
                foreach (ChatResponseUpdate update in held)
                {
                    yield return update;
                }

                while (await updates.MoveNextAsync())
                {
                    yield return updates.Current;
                }

                yield break;
            }
        }

        throw lastError ?? LlmChainException.NoToolCallingEndpoint(agentName);
    }

    public object? GetService(Type serviceType, object? serviceKey = null)
    {
        ArgumentNullException.ThrowIfNull(serviceType);

        return serviceKey is null && serviceType.IsInstanceOfType(this) ? this : null;
    }

    public void Dispose()
    {
        // The endpoint clients belong to the registry; this client owns nothing.
    }

    private List<LlmChainEntry> EntriesFor(ChatOptions? options)
    {
        bool usesTools = options?.Tools is { Count: > 0 };
        List<LlmChainEntry> entries = [];

        foreach (LlmChainEntry entry in chain)
        {
            if (usesTools && !entry.ToolCalling)
            {
                LlmLog.EndpointSkipped(logger, agentName, entry.ProfileName, entry.EndpointName, entry.Model);
            }
            else
            {
                entries.Add(entry);
            }
        }

        return entries;
    }

    // The SDK wraps every attempt's exception in an AggregateException once its retries are used up. When the caller
    // cancelled, the caller must see a cancellation, with the SDK's exception kept as the cause.
    private static OperationCanceledException CallerCancelled(AggregateException error, CancellationToken cancellationToken) =>
        new("The caller cancelled the request.", error, cancellationToken);

    private static LlmFailure? TransientFailure(Exception error, CancellationToken cancellationToken) =>
        LlmFailureClassifier.Classify(error, cancellationToken) is { IsTransient: true } failure ? failure : null;

    private void LogTransientFailure(LlmChainEntry entry, LlmFailure failure, int attempt) =>
        LlmLog.EndpointFailedTransiently(logger, agentName, entry.ProfileName, entry.EndpointName, entry.Model, failure.Kind, failure.HttpStatusCode, attempt);

    // Tagged when the call starts, so a call that fails on every endpoint still names its agent.
    private void TagCallingAgent() => Activity.Current?.SetTag(AgentNameTag, agentName);

    private void TagAnsweringEndpoint(LlmChainEntry entry, int attempt)
    {
        if (Activity.Current is { } span)
        {
            span.DisplayName = $"chat {entry.Model}";
            span.SetTag(RequestModelTag, entry.Model);
        }

        Activity.Current?.SetTag(ChainTag, routeName);
        Activity.Current?.SetTag(ProfileTag, entry.ProfileName);
        Activity.Current?.SetTag(EndpointTag, entry.EndpointName);
        Activity.Current?.SetTag(ModelTag, entry.Model);
        LlmLog.EndpointAnswered(logger, agentName, entry.ProfileName, entry.EndpointName, entry.Model, attempt);
    }

    // Tool calls are an answer even without text.
    private static bool IsBlank(ChatResponse response) =>
        string.IsNullOrWhiteSpace(response.Text)
        && !response.Messages.SelectMany(message => message.Contents).OfType<FunctionCallContent>().Any();

    private static bool IsMeaningful(ChatResponseUpdate update) =>
        !string.IsNullOrWhiteSpace(update.Text) || update.Contents.OfType<FunctionCallContent>().Any();
}
