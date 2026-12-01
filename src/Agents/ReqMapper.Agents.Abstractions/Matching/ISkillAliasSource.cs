namespace ReqMapper.Agents.Abstractions.Matching;

/// <summary>A port the host implements: reads the skill alias groups the user has confirmed.</summary>
public interface ISkillAliasSource
{
    /// <summary>Reads the confirmed alias groups.</summary>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>The confirmed groups; empty when there are none.</returns>
    ValueTask<IReadOnlyList<ConfirmedAliasGroup>> GetConfirmedGroupsAsync(CancellationToken cancellationToken);
}
