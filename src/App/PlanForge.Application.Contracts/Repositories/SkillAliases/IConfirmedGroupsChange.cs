namespace PlanForge.Application.Contracts.Repositories.SkillAliases;

/// <summary>
/// The owner's exclusive right to change confirmed alias groups, held until it is disposed. While
/// it is held, no other change for the same owner can start, so "check for overlap, then save"
/// cannot interleave with another one. Disposing without <see cref="CommitAsync"/> discards the save.
/// </summary>
public interface IConfirmedGroupsChange : IAsyncDisposable
{
    /// <summary>Saves the tracked changes and releases the right to change.</summary>
    Task CommitAsync(CancellationToken cancellationToken);
}
