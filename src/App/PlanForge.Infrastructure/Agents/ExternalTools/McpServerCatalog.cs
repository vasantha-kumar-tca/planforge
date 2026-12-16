using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using ModelContextProtocol.Client;
using PlanForge.Application.Contracts.Models.Integrations;

namespace PlanForge.Infrastructure.Agents.ExternalTools;

/// <summary>
/// Connects to the configured MCP servers over Streamable HTTP (ADR 0015). The one place that uses the MCP client
/// package. Everything that goes wrong on the way, except the caller's cancellation, means "unavailable".
/// </summary>
internal sealed class McpServerCatalog(
    IOptions<ExternalToolsOptions> options,
    TimeProvider timeProvider,
    ILoggerFactory loggerFactory) : IMcpServerCatalog
{
    private readonly ILogger _logger = loggerFactory.CreateLogger<McpServerCatalog>();

    public IReadOnlyCollection<string> ServerNames => options.Value.Servers.Keys;

    public async Task<McpServerSession> ConnectAsync(string serverName, CancellationToken cancellationToken)
    {
        ExternalToolServerOptions server = options.Value.Servers[serverName];

        return await ConnectOrUnavailableAsync(serverName, server.ConnectTimeout, token => OpenAsync(serverName, server, token), cancellationToken);
    }

    /// <summary>
    /// Runs <paramref name="open"/> under the connect timeout. Whatever goes wrong (a refused connection, a protocol or
    /// JSON error, the timeout) means "unavailable"; only the caller's own cancellation propagates. Separate from the
    /// MCP client so the failure handling can be tested without a server.
    /// </summary>
    internal async Task<McpServerSession> ConnectOrUnavailableAsync(
        string serverName, TimeSpan connectTimeout, Func<CancellationToken, Task<McpServerSession>> open, CancellationToken cancellationToken)
    {
        using CancellationTokenSource timeout = new(connectTimeout, timeProvider);
        using CancellationTokenSource linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, timeout.Token);
        try
        {
            return await open(linked.Token);
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            ExternalToolsLog.ServerUnavailable(_logger, serverName, exception.GetType().Name);
            return McpServerSession.UnavailableBecause(Classify(exception, timeout.IsCancellationRequested));
        }
    }

    // A category for the status page, never the exception text. Looks through wrapping exceptions for the cause.
    private static ExternalToolFailureKind Classify(Exception exception, bool timedOut)
    {
        if (timedOut)
        {
            return ExternalToolFailureKind.Timeout;
        }

        for (Exception? cause = exception; cause is not null; cause = cause.InnerException)
        {
            switch (cause)
            {
                case HttpRequestException { StatusCode: not null }:
                    return ExternalToolFailureKind.HttpError;
                case System.Net.Sockets.SocketException:
                    return ExternalToolFailureKind.Refused;
                case TimeoutException:
                    return ExternalToolFailureKind.Timeout;
            }
        }

        return ExternalToolFailureKind.Other;
    }

    private async Task<McpServerSession> OpenAsync(string serverName, ExternalToolServerOptions server, CancellationToken cancellationToken)
    {
        McpClient client = await McpClient.CreateAsync(CreateTransport(serverName, server), loggerFactory: loggerFactory, cancellationToken: cancellationToken);
        try
        {
            IList<McpClientTool> tools = await client.ListToolsAsync(cancellationToken: cancellationToken);
            return new McpServerSession([.. tools], client.DisposeAsync);
        }
        catch
        {
            await client.DisposeAsync();
            throw;
        }
    }

    private static HttpClientTransport CreateTransport(string serverName, ExternalToolServerOptions server)
    {
        Dictionary<string, string>? headers = string.IsNullOrWhiteSpace(server.ApiKeyHeader) || string.IsNullOrWhiteSpace(server.ApiKey)
            ? null
            : new() { [server.ApiKeyHeader] = server.ApiKey };

        return new HttpClientTransport(new HttpClientTransportOptions
        {
            Endpoint = new Uri(server.Url ?? throw new InvalidOperationException($"ExternalTools server {serverName} has no Url.")),
            Name = serverName,
            TransportMode = HttpTransportMode.StreamableHttp,
            ConnectionTimeout = server.ConnectTimeout,
            AdditionalHeaders = headers,
        });
    }
}
