using PlanForge.Agents.Abstractions.Matching;

namespace PlanForge.Agents.Tests.TestDoubles;

/// <summary>A host normaliser for tests: trimmed and upper-cased, like the pool's own keys.</summary>
internal sealed class UpperCaseSkillNameNormaliser : ISkillNameNormaliser
{
    public string ToKey(string skillName) => skillName.Trim().ToUpperInvariant();
}
