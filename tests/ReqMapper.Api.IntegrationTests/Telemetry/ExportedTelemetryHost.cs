using System.Collections.Concurrent;
using System.Diagnostics;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using OpenTelemetry;
using OpenTelemetry.Logs;
using OpenTelemetry.Trace;
using ReqMapper.Api.IntegrationTests.Integrations;
using ReqMapper.Infrastructure.Ai;

namespace ReqMapper.Api.IntegrationTests.Telemetry;

/// <summary>
/// The real API with the real OpenTelemetry pipeline switched on (an endpoint nobody listens on) and the real LLM
/// client stack over a fake network. A collecting processor sits next to the exporter, so a test sees exactly the
/// spans the sampler let through, and no <c>ActivityListener</c> samples anything the SDK would drop.
/// </summary>
internal sealed class ExportedTelemetryHost : IDisposable
{
    private const string UnreachableEndpoint = "http://127.0.0.1:1";

    private readonly CollectingSpanProcessor _spans = new();
    private readonly CollectingLogProcessor _logs = new();

    /// <summary>Every span that reached the exporter, in the order it ended.</summary>
    public IReadOnlyCollection<Activity> Spans => _spans.Spans;

    /// <summary>The ending spans of the LLM source, which are the chat spans.</summary>
    public IReadOnlyList<Activity> ChatSpans => [.. Spans.Where(span => span.Source.Name == "ReqMapper.Llm")];

    /// <summary>Every log record that reached the exporter, after the redactor ran.</summary>
    public IReadOnlyCollection<ExportedLogEntry> Logs => _logs.Entries;

    public WebApplicationFactory<Program> Create(
        ReqMapperApiFactory factory,
        HttpMessageHandler network,
        IReadOnlyDictionary<string, string?>? settings = null,
        Action<IServiceCollection>? configure = null) =>
        factory.WithWebHostBuilder(builder =>
        {
            builder.UseSetting("Telemetry:OtlpEndpoint", UnreachableEndpoint);
            foreach ((string key, string? value) in LlmTestHost.ValidSettings())
            {
                builder.UseSetting(key, value);
            }

            foreach ((string key, string? value) in settings ?? new Dictionary<string, string?>())
            {
                builder.UseSetting(key, value);
            }

            builder.ConfigureTestServices(services =>
            {
                services.AddHttpClient(LlmServiceCollectionExtensions.HttpClientName).ConfigurePrimaryHttpMessageHandler(() => network);
                services.ConfigureOpenTelemetryTracerProvider((_, tracing) => tracing.AddProcessor(_spans));
                services.ConfigureOpenTelemetryLoggerProvider((_, logging) => logging.AddProcessor(_logs));
                configure?.Invoke(services);
            });
        });

    public void Dispose()
    {
        _spans.Dispose();
        _logs.Dispose();
    }

    private sealed class CollectingLogProcessor : BaseProcessor<LogRecord>
    {
        public ConcurrentQueue<ExportedLogEntry> Entries { get; } = new();

        public override void OnEnd(LogRecord data) =>
            Entries.Enqueue(new ExportedLogEntry(
                data.CategoryName,
                data.LogLevel,
                data.FormattedMessage,
                data.Exception,
                (data.Attributes ?? []).ToDictionary(attribute => attribute.Key, attribute => attribute.Value),
                data.TraceId));
    }

    private sealed class CollectingSpanProcessor : BaseProcessor<Activity>
    {
        public ConcurrentQueue<Activity> Spans { get; } = new();

        public override void OnEnd(Activity data) => Spans.Enqueue(data);
    }
}
