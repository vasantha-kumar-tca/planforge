using System.Collections.Concurrent;
using System.Net;
using System.Text;
using System.Text.Json;

namespace PlanForge.Infrastructure.Tests.Ai;

/// <summary>A request as the fake endpoint saw it.</summary>
internal sealed record RecordedRequest(HttpMethod Method, Uri Uri, string? Authorization, string Body);

/// <summary>
/// The fake network under every endpoint client in these tests: records each request and answers from a
/// function, so no test touches a real endpoint.
/// </summary>
internal sealed class StubHttpHandler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> respond) : HttpMessageHandler
{
    private readonly ConcurrentQueue<RecordedRequest> _requests = new();

    public StubHttpHandler(Func<HttpRequestMessage, HttpResponseMessage> respond)
        : this((request, _) => Task.FromResult(respond(request)))
    {
    }

    public IReadOnlyCollection<RecordedRequest> Requests => _requests;

    public int RequestsTo(string host) => _requests.Count(request => request.Uri.Host == host);

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        string body = request.Content is null ? string.Empty : await request.Content.ReadAsStringAsync(cancellationToken);
        _requests.Enqueue(new RecordedRequest(
            request.Method,
            request.RequestUri ?? throw new InvalidOperationException("A request without a URI."),
            request.Headers.Authorization?.ToString(),
            body));

        return await respond(request, cancellationToken);
    }
}

/// <summary>Canned answers of an OpenAI-compatible Chat Completions endpoint.</summary>
internal static class Reply
{
    private const string ChatCompletionTemplate =
        """{"id":"chatcmpl-1","object":"chat.completion","created":1,"model":"m","choices":[{"index":0,"message":{"role":"assistant","content":__CONTENT__},"finish_reason":"stop"}],"usage":{"prompt_tokens":1,"completion_tokens":1,"total_tokens":2}}""";

    public static HttpResponseMessage Chat(string content) => new(HttpStatusCode.OK)
    {
        Content = new StringContent(
            ChatCompletionTemplate.Replace("__CONTENT__", JsonSerializer.Serialize(content), StringComparison.Ordinal),
            Encoding.UTF8,
            "application/json"),
    };

    /// <summary>A streamed (server-sent events) answer carrying <paramref name="content"/> in one chunk.</summary>
    public static HttpResponseMessage ChatStream(string content)
    {
        string chunk = $$"""{"id":"chatcmpl-1","object":"chat.completion.chunk","created":1,"model":"m","choices":[{"index":0,"delta":{"role":"assistant","content":{{JsonSerializer.Serialize(content)}}},"finish_reason":null}]}""";

        return new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent($"data: {chunk}\n\ndata: [DONE]\n\n", Encoding.UTF8, "text/event-stream"),
        };
    }

    /// <summary>An error status. <c>Retry-After: 0</c> keeps the SDK's own retries instant.</summary>
    public static HttpResponseMessage Status(HttpStatusCode status, string errorMessage = "the secret body that must never be stored")
    {
        var response = new HttpResponseMessage(status)
        {
            Content = new StringContent(JsonSerializer.Serialize(new { error = new { message = errorMessage } }), Encoding.UTF8, "application/json"),
        };
        response.Headers.Add("Retry-After", "0");

        return response;
    }
}

/// <summary>Hands every endpoint client the same fake handler, and remembers which client name was asked for.</summary>
internal sealed class StubHttpClientFactory(HttpMessageHandler handler) : IHttpClientFactory
{
    public List<string> RequestedNames { get; } = [];

    public HttpClient CreateClient(string name)
    {
        RequestedNames.Add(name);
        return new HttpClient(handler, disposeHandler: false) { Timeout = Timeout.InfiniteTimeSpan };
    }
}
