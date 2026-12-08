using System.Text.Json;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using ReqMapper.Infrastructure.Agents.ExternalTools;

namespace ReqMapper.Infrastructure.Tests.Agents.ExternalTools;

public sealed class McpServerCatalogTests
{
    private static readonly TimeSpan _connectTimeout = TimeSpan.FromSeconds(5);

    private static McpServerCatalog Catalog() =>
        new(Options.Create(ExternalToolsSettings.Valid().Bind()), TimeProvider.System, NullLoggerFactory.Instance);

    public static TheoryData<Exception> ServerFailures() =>
        [
            new HttpRequestException("refused"),
            new IOException("reset"),
            new JsonException("bad payload"),
            new TimeoutException("slow"),
            new InvalidOperationException("unexpected"),
        ];

    [Theory]
    [MemberData(nameof(ServerFailures))]
    public async Task Any_failure_while_connecting_means_the_server_is_unavailable(Exception failure)
    {
        McpServerSession session = await Catalog().ConnectOrUnavailableAsync(
            ExternalToolsSettings.Server, _connectTimeout, _ => throw failure, TestContext.Current.CancellationToken);

        session.IsAvailable.ShouldBeFalse();
    }

    [Fact]
    public async Task A_connect_that_outlasts_the_timeout_means_the_server_is_unavailable()
    {
        McpServerSession session = await Catalog().ConnectOrUnavailableAsync(
            ExternalToolsSettings.Server,
            TimeSpan.FromMilliseconds(1),
            async token =>
            {
                await Task.Delay(Timeout.InfiniteTimeSpan, token);
                return McpServerSession.Unavailable;
            },
            TestContext.Current.CancellationToken);

        session.IsAvailable.ShouldBeFalse();
    }

    [Fact]
    public async Task Cancellation_by_the_caller_propagates()
    {
        using CancellationTokenSource cancel = new();
        await cancel.CancelAsync();

        await Should.ThrowAsync<OperationCanceledException>(() => Catalog().ConnectOrUnavailableAsync(
            ExternalToolsSettings.Server,
            _connectTimeout,
            token =>
            {
                token.ThrowIfCancellationRequested();
                return Task.FromResult(McpServerSession.Unavailable);
            },
            cancel.Token));
    }

    [Fact]
    public async Task A_session_that_opens_is_returned_as_it_is()
    {
        McpServerSession opened = new([], () => ValueTask.CompletedTask);

        McpServerSession session = await Catalog().ConnectOrUnavailableAsync(
            ExternalToolsSettings.Server, _connectTimeout, _ => Task.FromResult(opened), TestContext.Current.CancellationToken);

        session.ShouldBeSameAs(opened);
    }
}
