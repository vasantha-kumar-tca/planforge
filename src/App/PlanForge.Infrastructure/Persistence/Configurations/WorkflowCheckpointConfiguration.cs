using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PlanForge.Domain.Ownership;
using PlanForge.Domain.Planning;

namespace PlanForge.Infrastructure.Persistence.Configurations;

/// <summary>
/// A checkpoint belongs to its run by ID only (no navigation) and carries its own owner so the owner
/// filter needs no join (ADR 0012). The database deletes a run's checkpoints with it.
/// </summary>
internal sealed class WorkflowCheckpointConfiguration : IEntityTypeConfiguration<WorkflowCheckpoint>
{
    public void Configure(EntityTypeBuilder<WorkflowCheckpoint> builder)
    {
        builder.ToTable("WorkflowCheckpoints");

        builder.Property(checkpoint => checkpoint.RunId)
            .HasConversion(id => id.Value, value => new PlanningRunId(value));
        builder.Property(checkpoint => checkpoint.CheckpointId).HasMaxLength(PlanningRunLimits.MaxCheckpointIdLength);
        builder.HasKey(checkpoint => new { checkpoint.RunId, checkpoint.CheckpointId });
        builder.HasOne<PlanningRun>()
            .WithMany()
            .HasForeignKey(checkpoint => checkpoint.RunId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.Property(checkpoint => checkpoint.OwnerId)
            .HasConversion(id => id.Value, value => new UserId(value))
            .IsRequired();
        builder.HasIndex(checkpoint => checkpoint.OwnerId);

        builder.Property(checkpoint => checkpoint.ParentCheckpointId).HasMaxLength(PlanningRunLimits.MaxCheckpointIdLength);
        // Not jsonb: jsonb reorders object keys, but the Agent Framework needs the polymorphic "$type"
        // to stay the first property. "text" keeps the payload byte for byte.
        builder.Property(checkpoint => checkpoint.Payload).HasColumnType("text").IsRequired();
        builder.Property(checkpoint => checkpoint.CreatedAt).IsRequired();
    }
}
