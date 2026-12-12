using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ReqMapper.Domain.Ownership;
using ReqMapper.Domain.ResourcePool;

namespace ReqMapper.Infrastructure.Persistence.Configurations;

internal sealed class TeamConfiguration : IEntityTypeConfiguration<Team>
{
    internal const string NameDisplayColumn = "Name";
    internal const string NameKeyColumn = "NameKey";
    internal const string UniqueNameIndex = "IX_Teams_OwnerId_NameKey";

    public void Configure(EntityTypeBuilder<Team> builder)
    {
        builder.ToTable("Teams");

        builder.HasKey(team => team.Id);
        builder.Property(team => team.Id)
            .HasConversion(id => id.Value, value => new TeamId(value))
            .ValueGeneratedNever();

        builder.Property(team => team.OwnerId)
            .HasConversion(id => id.Value, value => new UserId(value))
            .IsRequired();

        // Stored as the typed text; reading it again re-applies the name rule, so a stored name is always a valid TeamName.
        builder.Property(team => team.Name)
            .HasColumnName(NameDisplayColumn)
            .HasConversion(name => name.DisplayName, text => TeamName.Create(text).Value)
            .HasMaxLength(ResourcePoolLimits.MaxTeamNameLength)
            .IsRequired();

        // The comparison key is a shadow column the context fills from the name, so the database can hold the unique index.
        // Backstop for "team names are unique per owner, ignoring case": the use case checks first for a clear error.
        builder.Property<string>(NameKeyColumn).HasMaxLength(ResourcePoolLimits.MaxTeamNameLength).IsRequired();
        builder.HasIndex(team => team.OwnerId);
        builder.HasIndex(nameof(Team.OwnerId), NameKeyColumn).IsUnique().HasDatabaseName(UniqueNameIndex);
    }
}
