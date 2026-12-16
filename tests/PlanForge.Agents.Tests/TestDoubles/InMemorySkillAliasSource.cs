using PlanForge.Agents.Abstractions.Matching;

namespace PlanForge.Agents.Tests.TestDoubles;

/// <summary>A host alias source for tests: the confirmed groups it was built with.</summary>
internal sealed class InMemorySkillAliasSource(params ConfirmedAliasGroup[] groups) : ISkillAliasSource
{
    public ValueTask<IReadOnlyList<ConfirmedAliasGroup>> GetConfirmedGroupsAsync(CancellationToken cancellationToken) =>
        ValueTask.FromResult<IReadOnlyList<ConfirmedAliasGroup>>(groups);
}
