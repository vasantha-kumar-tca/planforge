using System.Collections.Concurrent;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.AI;
using PlanForge.Api.IntegrationTests.Planning;

namespace PlanForge.Api.IntegrationTests.Telemetry;

/// <summary>
/// A fake network that speaks the OpenAI chat-completions protocol and answers with the hand-written
/// <see cref="SampleScenarioChatClient"/>. Unlike a replaced <c>IChatClient</c>, a request goes through the real
/// pipeline: keyed clients, the fallback chain, the OpenTelemetry client and the SDK. A streaming request gets
/// server-sent events, and the usage chunk only when the request asked for it with <c>stream_options.include_usage</c>,
/// as a real endpoint does.
/// </summary>
internal sealed class ScenarioLlmNetwork(SampleScenario scenario) : HttpMessageHandler
{
    public const int PromptTokens = 11;
    public const int CompletionTokens = 7;

    private readonly SampleScenarioChatClient _model = new(scenario);

    /// <summary>For every streaming request seen so far, whether it asked for the usage chunk.</summary>
    public ConcurrentQueue<bool> StreamRequestsAskedForUsage { get; } = new();

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        string body = request.Content is null ? string.Empty : await request.Content.ReadAsStringAsync(cancellationToken);
        using JsonDocument document = JsonDocument.Parse(body);
        JsonElement root = document.RootElement;

        ChatResponse answer = await _model.GetResponseAsync(MessagesOf(root), cancellationToken: cancellationToken);
        string model = root.TryGetProperty("model", out JsonElement requested) ? requested.GetString() ?? string.Empty : string.Empty;

        if (!IsStreaming(root))
        {
            return Json(new JsonObject
            {
                ["id"] = "scenario",
                ["object"] = "chat.completion",
                ["created"] = 1,
                ["model"] = model,
                ["choices"] = new JsonArray(new JsonObject
                {
                    ["index"] = 0,
                    ["message"] = new JsonObject { ["role"] = "assistant", ["content"] = answer.Text },
                    ["finish_reason"] = "stop",
                }),
                ["usage"] = Usage(),
            });
        }

        bool askedForUsage = AsksForUsage(root);
        StreamRequestsAskedForUsage.Enqueue(askedForUsage);

        return ServerSentEvents(model, answer.Text, askedForUsage);
    }

    private static List<ChatMessage> MessagesOf(JsonElement root) =>
    [
        .. root.GetProperty("messages").EnumerateArray()
            .Select(message => new ChatMessage(ChatRole.User, TextOf(message.GetProperty("content")))),
    ];

    private static string TextOf(JsonElement content) => content.ValueKind == JsonValueKind.String
        ? content.GetString() ?? string.Empty
        : string.Join(' ', content.EnumerateArray().Select(part => part.TryGetProperty("text", out JsonElement text) ? text.GetString() : null));

    private static bool IsStreaming(JsonElement root) =>
        root.TryGetProperty("stream", out JsonElement stream) && stream.ValueKind == JsonValueKind.True;

    private static bool AsksForUsage(JsonElement root) =>
        root.TryGetProperty("stream_options", out JsonElement options)
        && options.TryGetProperty("include_usage", out JsonElement include)
        && include.ValueKind == JsonValueKind.True;

    private static JsonObject Usage() => new()
    {
        ["prompt_tokens"] = PromptTokens,
        ["completion_tokens"] = CompletionTokens,
        ["total_tokens"] = PromptTokens + CompletionTokens,
    };

    private static HttpResponseMessage Json(JsonObject body) => new(System.Net.HttpStatusCode.OK)
    {
        Content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json"),
    };

    private static HttpResponseMessage ServerSentEvents(string model, string text, bool withUsage)
    {
        StringBuilder events = new();
        events.Append(Chunk(model, new JsonObject { ["role"] = "assistant", ["content"] = text }, finishReason: null, usage: null));
        events.Append(Chunk(model, new JsonObject(), finishReason: "stop", usage: null));
        if (withUsage)
        {
            events.Append(Chunk(model, delta: null, finishReason: null, usage: Usage()));
        }

        events.Append("data: [DONE]\n\n");

        return new HttpResponseMessage(System.Net.HttpStatusCode.OK)
        {
            Content = new StringContent(events.ToString(), Encoding.UTF8, "text/event-stream"),
        };
    }

    private static string Chunk(string model, JsonObject? delta, string? finishReason, JsonObject? usage)
    {
        JsonObject chunk = new()
        {
            ["id"] = "scenario",
            ["object"] = "chat.completion.chunk",
            ["created"] = 1,
            ["model"] = model,
            ["choices"] = delta is null
                ? new JsonArray()
                : new JsonArray(new JsonObject { ["index"] = 0, ["delta"] = delta, ["finish_reason"] = finishReason }),
        };
        if (usage is not null)
        {
            chunk["usage"] = usage;
        }

        return $"data: {chunk.ToJsonString()}\n\n";
    }
}
