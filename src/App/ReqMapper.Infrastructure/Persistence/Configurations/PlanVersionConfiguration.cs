using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ReqMapper.Domain.Ownership;
using ReqMapper.Domain.Planning;
using ReqMapper.Domain.Projects;

namespace ReqMapper.Infrastructure.Persistence.Configurations;

/// <summary>
/// One row per plan version. The history (who, which run, which number, which edit) is mapped from the entity; the
/// plan itself is the agents library's data, so it lives in a shadow <c>Content</c> column as <c>jsonb</c> that
/// <see cref="Repositories.PlanVersionRepository"/> reads and writes. The database deletes versions with their
/// project (a run is only ever deleted with its project too).
/// </summary>
internal sealed class PlanVersionConfiguration : IEntityTypeConfiguration<PlanVersion>
{
    /// <summary>The unique index on (project, number); the repository recognises its violation by name.</summary>
    internal const string UniqueNumberIndex = "IX_PlanVersions_ProjectId_Number";

    /// <summary>The shadow column that holds the plan content as JSON.</summary>
    internal const string ContentColumn = "Content";

    /// <summary>The shadow column that holds the matcher's verified review as JSON; empty until one is stored.</summary>
    internal const string CommentaryColumn = "Commentary";

    /// <summary>The shadow column that holds the risk reviewer's verified review as JSON; empty until one is stored.</summary>
    internal const string RiskReviewColumn = "RiskReview";

    private const int AppliedSuggestionIdMaxLength = 20;

    private static readonly JsonSerializerOptions _json = new(JsonSerializerDefaults.Web);

    public void Configure(EntityTypeBuilder<PlanVersion> builder)
    {
        // Backstop for the Domain rule: numbers start at 1.
        builder.ToTable("PlanVersions", table =>
            table.HasCheckConstraint("CK_PlanVersions_Number", "\"Number\" > 0"));

        builder.HasKey(version => version.Id);
        builder.Property(version => version.Id)
            .HasConversion(id => id.Value, value => new PlanVersionId(value))
            .ValueGeneratedNever();

        builder.Property(version => version.OwnerId)
            .HasConversion(id => id.Value, value => new UserId(value))
            .IsRequired();
        builder.HasIndex(version => version.OwnerId);

        builder.Property(version => version.ProjectId)
            .HasConversion(id => id.Value, value => new ProjectId(value))
            .IsRequired();
        builder.HasOne<Project>()
            .WithMany()
            .HasForeignKey(version => version.ProjectId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(version => new { version.ProjectId, version.Number }, UniqueNumberIndex).IsUnique();

        builder.Property(version => version.RunId)
            .HasConversion(id => id.Value, value => new PlanningRunId(value))
            .IsRequired();
        builder.HasOne<PlanningRun>()
            .WithMany()
            .HasForeignKey(version => version.RunId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.Property(version => version.Number).IsRequired();
        builder.Property(version => version.CreatedAt).IsRequired();

        // The version this one was made from. Not a foreign key: versions are never removed one by one.
        builder.Property(version => version.BasedOnVersionId)
            .HasConversion(
                id => id == null ? (Guid?)null : id.Value.Value,
                value => value == null ? (PlanVersionId?)null : new PlanVersionId(value.Value));

        builder.Property(version => version.EstimateChange)
            .HasConversion(
                change => JsonSerializer.Serialize(change, _json),
                json => JsonSerializer.Deserialize<EstimateChange>(json, _json))
            .HasColumnType("jsonb");

        builder.Property(version => version.PinChanges)
            .HasConversion(
                changes => JsonSerializer.Serialize(changes, _json),
                json => JsonSerializer.Deserialize<List<PinChange>>(json, _json),
                new ValueComparer<IReadOnlyList<PinChange>?>(
                    (left, right) => left == null ? right == null : right != null && left.SequenceEqual(right),
                    changes => changes == null ? 0 : changes.Aggregate(0, (hash, change) => HashCode.Combine(hash, change)),
                    changes => changes == null ? null : changes.ToList()))
            .HasColumnType("jsonb");

        builder.Property(version => version.AppliedSuggestionId).HasMaxLength(AppliedSuggestionIdMaxLength);

        builder.Property<string>(ContentColumn).HasColumnType("jsonb").IsRequired();
        builder.Property<string?>(CommentaryColumn).HasColumnType("jsonb");
        builder.Property<string?>(RiskReviewColumn).HasColumnType("jsonb");
    }
}
