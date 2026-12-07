using ReqMapper.Application.Contracts.Models.Planning;
using ReqMapper.Domain.Planning;

namespace ReqMapper.Application.Contracts.Services.Plans;

/// <summary>Port: tells everyone watching the commentary on a plan version about a line of draft text. Never blocks.</summary>
public interface ICommentaryTextPublisher
{
    void Publish(PlanVersionId versionId, AgentTextResponse text);
}
