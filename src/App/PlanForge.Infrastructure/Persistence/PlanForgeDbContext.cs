using Microsoft.EntityFrameworkCore;
using PlanForge.Application.Contracts.Services.Ownership;
using PlanForge.Domain.Documents;
using PlanForge.Domain.Ownership;
using PlanForge.Domain.Planning;
using PlanForge.Domain.Projects;
using PlanForge.Domain.ResourcePool;
using PlanForge.Domain.SkillAliases;
using PlanForge.Infrastructure.Persistence.Configurations;
using PlanForge.Infrastructure.Persistence.Planning;

namespace PlanForge.Infrastructure.Persistence;

/// <summary>
/// The database. Every query on an owned entity is limited to the current owner by the
/// <see cref="OwnerFilterName"/> query filter (ADR 0012), so repositories never filter by owner
/// themselves and cannot forget to.
/// </summary>
public sealed class PlanForgeDbContext(DbContextOptions<PlanForgeDbContext> options, ICurrentUser currentUser)
    : DbContext(options)
{
    /// <summary>The key of the owner filter in the EF Core model.</summary>
    public const string OwnerFilterName = "Owner";

    public DbSet<TeamMember> TeamMembers => Set<TeamMember>();

    public DbSet<Team> Teams => Set<Team>();

    public DbSet<SkillAliasGroup> SkillAliasGroups => Set<SkillAliasGroup>();

    public DbSet<Project> Projects => Set<Project>();

    public DbSet<RequirementsDocument> RequirementsDocuments => Set<RequirementsDocument>();

    public DbSet<DocumentChunk> DocumentChunks => Set<DocumentChunk>();

    public DbSet<PlanningRun> PlanningRuns => Set<PlanningRun>();

    public DbSet<WorkflowCheckpoint> WorkflowCheckpoints => Set<WorkflowCheckpoint>();

    public DbSet<PlanVersion> PlanVersions => Set<PlanVersion>();

    /// <summary>
    /// The owner the filter compares with. It is read from this context instance every time a
    /// query runs. A value captured when the model was built would be shared by all contexts, because
    /// EF Core builds the model once.
    /// </summary>
    public UserId CurrentOwnerId => currentUser.Id;

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        PrepareColumnsForSave();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        PrepareColumnsForSave();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);

        modelBuilder.ApplyConfigurationsFromAssembly(typeof(PlanForgeDbContext).Assembly);

        modelBuilder.Entity<TeamMember>().HasQueryFilter(OwnerFilterName, member => member.OwnerId == CurrentOwnerId);
        modelBuilder.Entity<Team>().HasQueryFilter(OwnerFilterName, team => team.OwnerId == CurrentOwnerId);
        modelBuilder.Entity<SkillAliasGroup>().HasQueryFilter(OwnerFilterName, group => group.OwnerId == CurrentOwnerId);
        modelBuilder.Entity<Project>().HasQueryFilter(OwnerFilterName, project => project.OwnerId == CurrentOwnerId);
        modelBuilder.Entity<RequirementsDocument>().HasQueryFilter(OwnerFilterName, document => document.OwnerId == CurrentOwnerId);
        modelBuilder.Entity<DocumentChunk>().HasQueryFilter(OwnerFilterName, chunk => chunk.OwnerId == CurrentOwnerId);
        modelBuilder.Entity<PlanningRun>().HasQueryFilter(OwnerFilterName, run => run.OwnerId == CurrentOwnerId);
        modelBuilder.Entity<WorkflowCheckpoint>().HasQueryFilter(OwnerFilterName, checkpoint => checkpoint.OwnerId == CurrentOwnerId);
        modelBuilder.Entity<PlanVersion>().HasQueryFilter(OwnerFilterName, version => version.OwnerId == CurrentOwnerId);
        modelBuilder.Entity<StoredPlanningDigest>().HasQueryFilter(OwnerFilterName, digest => digest.OwnerId == CurrentOwnerId);
        modelBuilder.Entity<StoredPlanningBlueprint>().HasQueryFilter(OwnerFilterName, blueprint => blueprint.OwnerId == CurrentOwnerId);
    }

    private void PrepareColumnsForSave()
    {
        NumberListsInEntryOrder();
        KeyTeamNames();
    }

    // PostgreSQL returns rows in no guaranteed order, and a list has no key of its own, so each
    // skill and each alias stores its place in the list. Numbering by list index after every change
    // keeps the column equal to the entry order, and an unchanged item keeps its number (no UPDATE).
    private void NumberListsInEntryOrder()
    {
        NumberSkillsInEntryOrder();
        NumberAliasesInEntryOrder();
    }

    // The unique index on a team's name needs a column of its own, so the key of the name is copied to it before each save.
    private void KeyTeamNames()
    {
        foreach (Team team in ChangeTracker.Entries<Team>()
            .Where(entry => entry.State is EntityState.Added or EntityState.Modified)
            .Select(entry => entry.Entity)
            .ToList())
        {
            Entry(team).Property<string>(TeamConfiguration.NameKeyColumn).CurrentValue = team.Name.Key;
        }
    }

    private void NumberAliasesInEntryOrder()
    {
        List<SkillAliasGroup> groups = [.. ChangeTracker.Entries<SkillAliasGroup>()
            .Where(entry => entry.State is EntityState.Added or EntityState.Modified or EntityState.Unchanged)
            .Select(entry => entry.Entity)];

        foreach (SkillAliasGroup group in groups)
        {
            for (int position = 0; position < group.Aliases.Count; position++)
            {
                Entry(group.Aliases[position]).Property<int>(SkillAliasGroupConfiguration.PositionColumn).CurrentValue = position;
            }
        }
    }

    private void NumberSkillsInEntryOrder()
    {
        List<TeamMember> members = [.. ChangeTracker.Entries<TeamMember>()
            .Where(entry => entry.State is EntityState.Added or EntityState.Modified or EntityState.Unchanged)
            .Select(entry => entry.Entity)];

        foreach (TeamMember member in members)
        {
            for (int position = 0; position < member.Skills.Count; position++)
            {
                Entry(member.Skills[position]).Property<int>(TeamMemberConfiguration.PositionColumn).CurrentValue = position;
            }
        }
    }
}
