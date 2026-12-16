using PlanForge.Application.Contracts.Models.Integrations;

namespace PlanForge.Application.Contracts.Services.Integrations;

/// <summary>
/// Port: reads what the startup probe found out about each configured LLM endpoint.
/// The implementation serves a cache, so a read never calls an endpoint.
/// </summary>
public interface ILlmEndpointStatusReader
{
    LlmProbeSnapshot Read();
}
