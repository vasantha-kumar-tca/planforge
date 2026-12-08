using ReqMapper.Application.Contracts.Models.Integrations;
using ReqMapper.Application.Contracts.Services.Integrations;
using ReqMapper.Application.Helpers.ExternalTools;
using ReqMapper.Application.Models.Integrations;

namespace ReqMapper.Application.Services.Integrations;

/// <summary>Maps the cached probe results to the response, with fixed copy for each failure kind.</summary>
public sealed class GetExternalToolsStatusHandler(IExternalToolsStatusReader reader)
{
    /// <summary>Synchronous: the reader serves a cache and does no I/O.</summary>
    public ExternalToolsStatusResponse Handle()
    {
        ExternalToolsSnapshot snapshot = reader.Read();

        return new ExternalToolsStatusResponse(
            snapshot.State,
            [
                .. snapshot.Servers
                    .OrderBy(server => server.Name, StringComparer.OrdinalIgnoreCase)
                    .Select(ToItem),
            ]);
    }

    private static ExternalToolServerStatusItem ToItem(ExternalToolServerSnapshot server)
    {
        List<AgentToolGrantItem> agents =
        [
            .. server.AgentTools
                .Where(grant => grant.Value.Count > 0)
                .OrderBy(grant => grant.Key, StringComparer.OrdinalIgnoreCase)
                .Select(grant => new AgentToolGrantItem(grant.Key, DisplayNameFormatter.Format(grant.Key), grant.Value)),
        ];

        return new ExternalToolServerStatusItem(
            server.Name,
            DisplayNameFormatter.Format(server.Name),
            server.Host,
            agents.Count > 0,
            server.Status,
            ReasonFor(server),
            server.CheckedAt,
            agents,
            server.MissingTools);
    }

    private static string? ReasonFor(ExternalToolServerSnapshot server) => server.Status == ExternalToolServerStatus.Unreachable
        ? server.FailureKind switch
        {
            ExternalToolFailureKind.Timeout => "Did not answer in time.",
            ExternalToolFailureKind.Refused => "The connection was refused.",
            ExternalToolFailureKind.HttpError => "The server answered with an HTTP error.",
            _ => "Unexpected error; see the log.",
        }
        : null;
}
