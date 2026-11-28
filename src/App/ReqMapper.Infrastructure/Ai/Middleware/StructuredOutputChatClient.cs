using Microsoft.Extensions.AI;
using ReqMapper.Infrastructure.Ai.Options;

namespace ReqMapper.Infrastructure.Ai.Middleware;

/// <summary>
/// Adapts a structured-output request to what one endpoint supports (ADR 0010, Adapter). The agents library
/// always asks the same way, with a JSON schema <see cref="ChatOptions.ResponseFormat"/>; this client rewrites
/// the request for an endpoint that cannot honour it.
/// </summary>
/// <remarks>
/// <list type="bullet">
/// <item><see cref="StructuredOutputSupport.JsonSchema"/>: the request passes through unchanged.</item>
/// <item><see cref="StructuredOutputSupport.JsonObject"/>: a schema format becomes plain JSON mode and the schema
/// goes into the system message.</item>
/// <item><see cref="StructuredOutputSupport.None"/>: the format is removed and the schema goes into the system message.</item>
/// </list>
/// It only adapts the request. It never retries, never judges blank content (<c>FallbackChatClient</c> does) and
/// never parses or repairs JSON (the agents library validates every response). The caller's options and messages
/// are cloned, never changed.
/// </remarks>
internal sealed class StructuredOutputChatClient(IChatClient innerClient, StructuredOutputSupport support)
    : DelegatingChatClient(innerClient)
{
    private const string SchemaInstruction =
        "Reply with a single JSON value that matches this JSON schema, and nothing else (no prose, no code fences).";

    public override Task<ChatResponse> GetResponseAsync(
        IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(messages);

        (IEnumerable<ChatMessage> adaptedMessages, ChatOptions? adaptedOptions) = Adapt(messages, options);

        return base.GetResponseAsync(adaptedMessages, adaptedOptions, cancellationToken);
    }

    public override IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
        IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(messages);

        (IEnumerable<ChatMessage> adaptedMessages, ChatOptions? adaptedOptions) = Adapt(messages, options);

        return base.GetStreamingResponseAsync(adaptedMessages, adaptedOptions, cancellationToken);
    }

    private (IEnumerable<ChatMessage> Messages, ChatOptions? Options) Adapt(IEnumerable<ChatMessage> messages, ChatOptions? options)
    {
        if (support == StructuredOutputSupport.JsonSchema || options?.ResponseFormat is not ChatResponseFormatJson format)
        {
            return (messages, options);
        }

        ChatOptions adaptedOptions = options.Clone();
        adaptedOptions.ResponseFormat = support == StructuredOutputSupport.JsonObject ? ChatResponseFormat.Json : null;

        return format.Schema is { } schema
            ? (WithSchemaInSystemMessage(messages, schema.GetRawText()), adaptedOptions)
            : (messages, adaptedOptions);
    }

    private static List<ChatMessage> WithSchemaInSystemMessage(IEnumerable<ChatMessage> messages, string schemaJson)
    {
        string instruction = $"{SchemaInstruction}{Environment.NewLine}{schemaJson}";
        List<ChatMessage> adapted = [.. messages];
        int systemIndex = adapted.FindIndex(message => message.Role == ChatRole.System);

        if (systemIndex < 0)
        {
            adapted.Insert(0, new ChatMessage(ChatRole.System, instruction));
            return adapted;
        }

        ChatMessage system = adapted[systemIndex].Clone();
        system.Contents = [new TextContent($"{system.Text}{Environment.NewLine}{Environment.NewLine}{instruction}")];
        adapted[systemIndex] = system;

        return adapted;
    }
}
