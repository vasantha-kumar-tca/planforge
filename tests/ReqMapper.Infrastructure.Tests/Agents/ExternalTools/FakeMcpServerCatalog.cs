using ReqMapper.Infrastructure.Agents.ExternalTools;

namespace ReqMapper.Infrastructure.Tests.Agents.ExternalTools;

/// <summary>
/// A scripted <see cref="IMcpServerCatalog"/>. Hand-written because the interface is internal, which NSubstitute
/// cannot proxy without a second InternalsVisibleTo in the production project.
/// </summary>
internal sealed class FakeMcpServerCatalog : IMcpServerCatalog
{
    private readonly Dictionary<string, Func<McpServerSession>> _servers = new(StringComparer.Ordinal);

    public IReadOnlyCollection<string> ServerNames => _servers.Keys;

    /// <summary>The servers that were connected to, in order.</summary>
    public List<string> Connected { get; } = [];

    public FakeMcpServerCatalog Serving(string server, McpServerSession session)
    {
        _servers[server] = () => session;
        return this;
    }

    public FakeMcpServerCatalog Cancelling(string server)
    {
        _servers[server] = () => throw new OperationCanceledException();
        return this;
    }

    public FakeMcpServerCatalog Throwing(string server, Exception exception)
    {
        _servers[server] = () => throw exception;
        return this;
    }

    public Task<McpServerSession> ConnectAsync(string serverName, CancellationToken cancellationToken)
    {
        Connected.Add(serverName);

        return Task.FromResult(_servers[serverName]());
    }
}
