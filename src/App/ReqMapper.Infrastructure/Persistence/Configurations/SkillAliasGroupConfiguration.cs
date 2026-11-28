using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ReqMapper.Domain.Ownership;
using ReqMapper.Domain.ResourcePool;
using ReqMapper.Domain.SkillAliases;

namespace ReqMapper.Infrastructure.Persistence.Configurations;

internal sealed class SkillAliasGroupConfiguration : IEntityTypeConfiguration<SkillAliasGroup>
{
    public const string AliasTableName = "SkillAliasGroupSkills";
    internal const string PositionColumn = "Position";
    private const string GroupIdColumn = "SkillAliasGroupId";
    private const string AliasIdColumn = "Id";
    private const int StatusMaxLength = 20;

    public void Configure(EntityTypeBuilder<SkillAliasGroup> builder)
    {
        builder.ToTable("SkillAliasGroups");

        builder.HasKey(group => group.Id);
        builder.Property(group => group.Id)
            .HasConversion(id => id.Value, value => new SkillAliasGroupId(value))
            .ValueGeneratedNever();

        builder.Property(group => group.OwnerId)
            .HasConversion(id => id.Value, value => new UserId(value))
            .IsRequired();
        builder.HasIndex(group => group.OwnerId);

        // One column holds the typed name; reading it back derives the key again with the Domain's rule,
        // so the key can never disagree with it.
        builder.Property(group => group.CanonicalName)
            .HasConversion(name => name.DisplayName, value => SkillName.Create(value).Value)
            .HasMaxLength(ResourcePoolLimits.MaxSkillNameLength)
            .IsRequired();

        // Stored as text so the table stays readable and reordering the enum cannot change its meaning.
        builder.Property(group => group.Status)
            .HasConversion<string>()
            .HasMaxLength(StatusMaxLength)
            .IsRequired();

        builder.Property(group => group.CreatedAt).IsRequired();
        builder.Property(group => group.UpdatedAt).IsRequired();

        // AllNames is the canonical name plus the aliases, computed from what is stored.
        builder.Ignore(group => group.AllNames);

        builder.OwnsMany(group => group.Aliases, ConfigureAliases);
        builder.Navigation(group => group.Aliases).UsePropertyAccessMode(PropertyAccessMode.Field);
    }

    private static void ConfigureAliases(OwnedNavigationBuilder<SkillAliasGroup, SkillName> aliases)
    {
        aliases.ToTable(AliasTableName);
        aliases.WithOwner().HasForeignKey(GroupIdColumn);

        // An alias is a value with no identity, so the row gets a technical key. The order the user
        // entered is stored in Position, which the context sets from the list index.
        aliases.Property<int>(AliasIdColumn).ValueGeneratedOnAdd();
        aliases.HasKey(GroupIdColumn, AliasIdColumn);
        aliases.Property<int>(PositionColumn).IsRequired();

        // Backstop for the domain rule "no two names share a key" among the aliases.
        aliases.HasIndex(GroupIdColumn, nameof(SkillName.Key)).IsUnique();

        aliases.Property(name => name.DisplayName).HasMaxLength(ResourcePoolLimits.MaxSkillNameLength).IsRequired();
        aliases.Property(name => name.Key).HasMaxLength(ResourcePoolLimits.MaxSkillNameLength).IsRequired();
    }
}
