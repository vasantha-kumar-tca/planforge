using PlanForge.Agents.Abstractions.Matching;
using PlanForge.Domain.ResourcePool;

namespace PlanForge.Infrastructure.Agents;

/// <summary>
/// Adapter: gives the agents library the Domain's skill-name rule, so the library and the pool compare
/// names exactly the same way (ADR 0013).
/// </summary>
public sealed class DomainSkillNameNormaliser : ISkillNameNormaliser
{
    public string ToKey(string skillName) => SkillName.ToKey(skillName);
}
