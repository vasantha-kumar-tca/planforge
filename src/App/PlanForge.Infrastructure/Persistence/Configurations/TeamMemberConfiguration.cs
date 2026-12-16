using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using PlanForge.Domain.Ownership;
using PlanForge.Domain.ResourcePool;

namespace PlanForge.Infrastructure.Persistence.Configurations;

internal sealed class TeamMemberConfiguration : IEntityTypeConfiguration<TeamMember>
{
    public const string SkillTableName = "TeamMemberSkills";
    internal const string TeamMemberIdColumn = "TeamMemberId";
    internal const string PositionColumn = "Position";

    /// <summary>
    /// Digits in total of the hours column. With the decimals limit as scale, 5 leaves three digits
    /// before the point (up to 999.99), enough for the highest policy maximum, 168 hours a week.
    /// </summary>
    internal const int WeeklyCapacityHoursPrecision = 5;
    private const string SkillIdColumn = "Id";
    private const string SkillKeyColumn = "Key";

    public void Configure(EntityTypeBuilder<TeamMember> builder)
    {
        builder.ToTable("TeamMembers");

        builder.HasKey(member => member.Id);
        builder.Property(member => member.Id)
            .HasConversion(id => id.Value, value => new MemberId(value))
            .ValueGeneratedNever();

        builder.Property(member => member.OwnerId)
            .HasConversion(id => id.Value, value => new UserId(value))
            .IsRequired();
        builder.HasIndex(member => member.OwnerId);

        builder.Property(member => member.Name)
            .HasMaxLength(ResourcePoolLimits.MaxNameLength)
            .IsRequired();

        // numeric(5,2): the scale is the Domain's decimals limit, so every accepted value is stored
        // exactly and nothing is rounded.
        builder.ComplexProperty(
            member => member.WeeklyCapacity,
            capacity => capacity.Property(c => c.Hours)
                .HasColumnName("WeeklyCapacityHours")
                .HasPrecision(WeeklyCapacityHoursPrecision, ResourcePoolLimits.MaxWeeklyCapacityDecimalPlaces));

        builder.OwnsOne(member => member.YearsOfExperience, ConfigureYearsColumn);

        // Zero or one team. Deleting a team leaves its members with no team (the use case clears them; this is the backstop).
        builder.Property(member => member.TeamId)
            .HasConversion(new ValueConverter<TeamId, Guid>(id => id.Value, value => new TeamId(value)));
        builder.HasOne<Team>()
            .WithMany()
            .HasForeignKey(member => member.TeamId)
            .OnDelete(DeleteBehavior.SetNull);
        builder.HasIndex(member => member.TeamId);

        builder.OwnsMany(member => member.Skills, ConfigureSkills);
        builder.Navigation(member => member.Skills).UsePropertyAccessMode(PropertyAccessMode.Field);
    }

    private static void ConfigureSkills(OwnedNavigationBuilder<TeamMember, MemberSkill> skills)
    {
        skills.ToTable(SkillTableName);
        skills.WithOwner().HasForeignKey(TeamMemberIdColumn);

        // A skill is a value with no identity, so the row gets a technical key: Id, an identity column
        // that PostgreSQL numbers. The order the user entered is stored in Position, which the
        // context sets from the list index (PlanForgeDbContext) and the repository loads by.
        skills.Property<int>(SkillIdColumn).ValueGeneratedOnAdd();
        skills.HasKey(TeamMemberIdColumn, SkillIdColumn);
        skills.Property<int>(PositionColumn).IsRequired();

        skills.OwnsOne(skill => skill.Name, name =>
        {
            // The name shares the skill's row, so its owner key columns are the skill's key columns.
            name.WithOwner().HasForeignKey(TeamMemberIdColumn, SkillIdColumn);

            // Backstop for AC 6: the domain already rejects a duplicate, the database refuses one
            // written around it. The index is declared here because the key is a property of the name.
            name.HasIndex(TeamMemberIdColumn, nameof(SkillName.Key)).IsUnique();

            name.Property(n => n.DisplayName).HasColumnName("DisplayName").HasMaxLength(ResourcePoolLimits.MaxSkillNameLength).IsRequired();
            name.Property(n => n.Key).HasColumnName(SkillKeyColumn).HasMaxLength(ResourcePoolLimits.MaxSkillNameLength).IsRequired();
        });
        skills.OwnsOne(skill => skill.Proficiency, proficiency =>
            proficiency.Property(p => p.Value).HasColumnName("Proficiency").IsRequired());
        skills.OwnsOne(skill => skill.YearsOfExperience, years =>
        {
            years.WithOwner().HasForeignKey(TeamMemberIdColumn, SkillIdColumn);
            ConfigureYearsColumn(years);
        });
    }

    // Optional owned value: a nullable integer column in the owner row, null when not recorded. The
    // upper bound is a policy value, so the database holds no check for it.
    private static void ConfigureYearsColumn<TOwner>(OwnedNavigationBuilder<TOwner, YearsOfExperience> years)
        where TOwner : class
    {
        years.Property(y => y.Value).HasColumnName(nameof(YearsOfExperience));
    }
}
