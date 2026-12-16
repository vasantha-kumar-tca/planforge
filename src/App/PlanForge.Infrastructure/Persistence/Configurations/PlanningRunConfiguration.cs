using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using PlanForge.Domain.Documents;
using PlanForge.Domain.Ownership;
using PlanForge.Domain.Planning;
using PlanForge.Domain.Projects;
using PlanForge.Domain.ResourcePool;

namespace PlanForge.Infrastructure.Persistence.Configurations;

/// <summary>
/// The run row is also the planning job (ADR 0026). The project is referenced by its ID only; the
/// database deletes a project's runs with it. The unique index on running rows is the database's
/// backstop for "one running run per project".
/// </summary>
internal sealed class PlanningRunConfiguration : IEntityTypeConfiguration<PlanningRun>
{
    /// <summary>The unique filtered index that allows one running run per project; the repository recognises its violation by name.</summary>
    internal const string OneRunningRunPerProjectIndex = "IX_PlanningRuns_ProjectId_Running";

    // Both indexes are named when declared: two unnamed declarations on the same column would be one index, the second replacing the first.
    private const string ProjectIndex = "IX_PlanningRuns_ProjectId";

    private const int EnumTextMaxLength = 32;

    public void Configure(EntityTypeBuilder<PlanningRun> builder)
    {
        builder.ToTable("PlanningRuns");

        builder.HasKey(run => run.Id);
        builder.Property(run => run.Id)
            .HasConversion(id => id.Value, value => new PlanningRunId(value))
            .ValueGeneratedNever();

        builder.Property(run => run.OwnerId)
            .HasConversion(id => id.Value, value => new UserId(value))
            .IsRequired();
        builder.HasIndex(run => run.OwnerId);

        builder.Property(run => run.ProjectId)
            .HasConversion(id => id.Value, value => new ProjectId(value))
            .IsRequired();
        builder.HasOne<Project>()
            .WithMany()
            .HasForeignKey(run => run.ProjectId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(run => run.ProjectId, ProjectIndex);
        builder.HasIndex(run => run.ProjectId, OneRunningRunPerProjectIndex)
            .IsUnique()
            .HasFilter($"\"Status\" = '{nameof(PlanningRunStatus.Running)}'");

        // The snapshot of ready documents is one uuid[] column: it is written once and read as a whole.
        builder.Property(run => run.DocumentIds)
            .HasConversion(
                ids => ids.Select(id => id.Value).ToArray(),
                values => values.Select(value => new DocumentId(value)).ToArray(),
                new ValueComparer<IReadOnlyList<DocumentId>>(
                    (left, right) => left == null ? right == null : right != null && left.SequenceEqual(right),
                    ids => ids.Aggregate(0, (hash, id) => HashCode.Combine(hash, id)),
                    ids => ids.ToArray()))
            .HasColumnType("uuid[]")
            .IsRequired();

        // Enums are stored as text so the table stays readable and reordering an enum cannot change its meaning.
        builder.Property(run => run.Status).HasConversion<string>().HasMaxLength(EnumTextMaxLength).IsRequired();
        builder.Property(run => run.Stage).HasConversion<string>().HasMaxLength(EnumTextMaxLength).IsRequired();

        builder.Property(run => run.MapParallelism).IsRequired();
        builder.Property(run => run.TopologyVersion).IsRequired();
        builder.Property(run => run.ChunksAnalysed).IsRequired();
        builder.Property(run => run.ChunkTotal).IsRequired();
        builder.Property(run => run.ResumeAttempts).IsRequired();

        builder.ComplexProperty(run => run.Failure, failure =>
        {
            failure.Property(f => f.Code).HasColumnName("FailureCode").HasMaxLength(PlanningRunLimits.MaxFailureCodeLength);
            failure.Property(f => f.Message).HasColumnName("FailureMessage").HasMaxLength(PlanningRunLimits.MaxFailureMessageLength);
        });

        // Warnings are a few small records read with the run, so they are one jsonb column (stage and code stored as text).
        builder.OwnsMany(run => run.Warnings, warnings =>
        {
            warnings.ToJson("Warnings");
            warnings.Property(warning => warning.Stage).HasConversion<string>().HasMaxLength(EnumTextMaxLength);
            warnings.Property(warning => warning.Code).HasConversion<string>().HasMaxLength(EnumTextMaxLength);
        });
        builder.Navigation(run => run.Warnings).UsePropertyAccessMode(PropertyAccessMode.Field);

        // The clarification is a reason, a summary and a few questions read with the run, so it is one nullable jsonb column.
        // The reason is stored as text. A row saved before reasons existed has no reason in its JSON and reads as the first value, NotBuildable.
        builder.OwnsOne(run => run.Clarification, clarification =>
        {
            clarification.ToJson("Clarification");
            clarification.Property(value => value.Reason).HasConversion<string>().HasMaxLength(EnumTextMaxLength);
        });

        // The scope snapshot (ADR 0060) is one jsonb column: the mode as text, and the picked teams and their members as they were.
        // A run saved before scopes existed gets the column default "{}", which reads as the entire pool (the first mode,
        // with no teams or members); the migration's default comes from EF's required JSON column.
        builder.OwnsOne(run => run.Scope, scope =>
        {
            scope.ToJson("Scope");
            scope.Property(value => value.Mode).HasConversion<string>().HasMaxLength(EnumTextMaxLength);
            scope.PrimitiveCollection(value => value.TeamIds).ElementType().HasConversion(
                new ValueConverter<TeamId, Guid>(id => id.Value, value => new TeamId(value)));
            scope.PrimitiveCollection(value => value.MemberIds).ElementType().HasConversion(
                new ValueConverter<MemberId, Guid>(id => id.Value, value => new MemberId(value)));
        });
        builder.Navigation(run => run.Scope).IsRequired();

        builder.Property(run => run.CreatedAt).IsRequired();
        builder.Property(run => run.UpdatedAt).IsRequired();
    }
}
