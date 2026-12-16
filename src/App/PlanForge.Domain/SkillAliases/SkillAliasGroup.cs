using PlanForge.Domain.Ownership;
using PlanForge.Domain.ResourcePool;
using PlanForge.Domain.Results;

namespace PlanForge.Domain.SkillAliases;

/// <summary>
/// Skill names that mean the same skill, owned by one user (ADR 0013). The aggregate root.
/// Only a <see cref="SkillAliasGroupStatus.Confirmed"/> group changes matching and counts.
/// A suggestion is confirmed or rejected; a confirmed group is edited or deleted, never rejected;
/// a rejected group is kept as it is. This type checks status only: whether a group overlaps
/// another confirmed group is <see cref="ConfirmedAliasGroups"/>' job.
/// </summary>
public sealed class SkillAliasGroup
{
    private readonly List<SkillName> _aliases = [];

    private SkillAliasGroup(
        SkillAliasGroupId id,
        UserId ownerId,
        AliasGroupDefinition definition,
        SkillAliasGroupStatus status,
        DateTimeOffset now)
        : this(id, ownerId, definition.CanonicalName, status, now, now) =>
        _aliases.AddRange(definition.Aliases);

    // The constructor EF Core uses to load a stored group: each parameter is bound to the property of
    // the same name, and the aliases are then filled into the list. It is private, so a group still
    // only comes from Suggest or CreateConfirmed.
    private SkillAliasGroup(
        SkillAliasGroupId id,
        UserId ownerId,
        SkillName canonicalName,
        SkillAliasGroupStatus status,
        DateTimeOffset createdAt,
        DateTimeOffset updatedAt)
    {
        Id = id;
        OwnerId = ownerId;
        CanonicalName = canonicalName;
        Status = status;
        CreatedAt = createdAt;
        UpdatedAt = updatedAt;
    }

    public SkillAliasGroupId Id { get; }

    /// <summary>The owner. Set once at creation and never changed (ADR 0012).</summary>
    public UserId OwnerId { get; }

    public SkillName CanonicalName { get; private set; }

    /// <summary>The aliases in the order they were entered.</summary>
    public IReadOnlyList<SkillName> Aliases => _aliases;

    public SkillAliasGroupStatus Status { get; private set; }

    public DateTimeOffset CreatedAt { get; }

    public DateTimeOffset UpdatedAt { get; private set; }

    /// <summary>The canonical name followed by the aliases.</summary>
    public IEnumerable<SkillName> AllNames => _aliases.Prepend(CanonicalName);

    /// <summary>A group proposed by the assistant, waiting for review.</summary>
    public static SkillAliasGroup Suggest(UserId ownerId, AliasGroupDefinition definition, DateTimeOffset now) =>
        Create(ownerId, definition, SkillAliasGroupStatus.Suggested, now);

    /// <summary>A group made by hand: confirmed from the start.</summary>
    public static SkillAliasGroup CreateConfirmed(UserId ownerId, AliasGroupDefinition definition, DateTimeOffset now) =>
        Create(ownerId, definition, SkillAliasGroupStatus.Confirmed, now);

    /// <summary>Replaces canonical name and aliases. The status stays; a rejected group cannot be edited.</summary>
    public Result Edit(AliasGroupDefinition definition, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(definition);

        if (Status == SkillAliasGroupStatus.Rejected)
        {
            return Result.Failure(SkillAliasErrors.RejectedGroupNotEditable);
        }

        CanonicalName = definition.CanonicalName;
        _aliases.Clear();
        _aliases.AddRange(definition.Aliases);
        UpdatedAt = now;
        return Result.Success();
    }

    public Result Confirm(DateTimeOffset now) => MoveFromSuggested(SkillAliasGroupStatus.Confirmed, now);

    public Result Reject(DateTimeOffset now) => MoveFromSuggested(SkillAliasGroupStatus.Rejected, now);

    private static SkillAliasGroup Create(
        UserId ownerId, AliasGroupDefinition definition, SkillAliasGroupStatus status, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(definition);
        if (ownerId == default)
        {
            throw new ArgumentException("A skill alias group needs an owner.", nameof(ownerId));
        }

        return new SkillAliasGroup(SkillAliasGroupId.New(), ownerId, definition, status, now);
    }

    private Result MoveFromSuggested(SkillAliasGroupStatus target, DateTimeOffset now)
    {
        if (Status != SkillAliasGroupStatus.Suggested)
        {
            return Result.Failure(SkillAliasErrors.NotSuggested);
        }

        Status = target;
        UpdatedAt = now;
        return Result.Success();
    }
}
