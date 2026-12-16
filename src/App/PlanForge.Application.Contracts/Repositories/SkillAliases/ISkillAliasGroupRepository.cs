using PlanForge.Domain.SkillAliases;

namespace PlanForge.Application.Contracts.Repositories.SkillAliases;

/// <summary>
/// Port: where skill alias groups are stored. Only the current owner's groups are visible, so a
/// group of another owner is simply not found.
/// </summary>
public interface ISkillAliasGroupRepository
{
    /// <summary>All groups of the current owner, whatever their status, in no particular order. Not tracked.</summary>
    Task<IReadOnlyList<SkillAliasGroup>> ListAsync(CancellationToken cancellationToken);

    /// <summary>The tracked group, or <see langword="null"/> when there is none with this ID (or it is another owner's).</summary>
    Task<SkillAliasGroup?> FindAsync(SkillAliasGroupId id, CancellationToken cancellationToken);

    /// <summary>
    /// Waits until no other change to this owner's confirmed groups is running, then holds the owner's
    /// right to change them. Call it before reading anything the overlap check depends on, and finish
    /// with <see cref="IConfirmedGroupsChange.CommitAsync"/> instead of <see cref="SaveChangesAsync"/>.
    /// </summary>
    Task<IConfirmedGroupsChange> BeginConfirmedGroupsChangeAsync(CancellationToken cancellationToken);

    void Add(SkillAliasGroup group);

    void Remove(SkillAliasGroup group);

    Task SaveChangesAsync(CancellationToken cancellationToken);
}
