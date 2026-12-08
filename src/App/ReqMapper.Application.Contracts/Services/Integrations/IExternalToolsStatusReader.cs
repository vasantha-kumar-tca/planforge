using ReqMapper.Application.Contracts.Models.Integrations;

namespace ReqMapper.Application.Contracts.Services.Integrations;

/// <summary>
/// Port: reads what the startup probe found out about each configured external tool server and which agents may use
/// which tools. The implementation serves a cache, so a read never calls a server.
/// </summary>
public interface IExternalToolsStatusReader
{
    ExternalToolsSnapshot Read();
}
