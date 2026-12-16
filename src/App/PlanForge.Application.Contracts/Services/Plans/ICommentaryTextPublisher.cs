using PlanForge.Application.Contracts.Models.Planning;
using PlanForge.Domain.Planning;

namespace PlanForge.Application.Contracts.Services.Plans;

/// <summary>Port: tells everyone watching the commentary on a plan version about a line of draft text. Never blocks.</summary>
public interface ICommentaryTextPublisher
{
    void Publish(PlanVersionId versionId, AgentTextResponse text);
}
