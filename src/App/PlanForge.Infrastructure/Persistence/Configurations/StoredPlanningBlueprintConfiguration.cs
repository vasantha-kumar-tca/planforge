using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PlanForge.Domain.Ownership;
using PlanForge.Domain.Planning;
using PlanForge.Infrastructure.Persistence.Planning;

namespace PlanForge.Infrastructure.Persistence.Configurations;

/// <summary>One blueprint per run, both versions stored as <c>jsonb</c>. The database deletes it with its run.</summary>
internal sealed class StoredPlanningBlueprintConfiguration : IEntityTypeConfiguration<StoredPlanningBlueprint>
{
    public void Configure(EntityTypeBuilder<StoredPlanningBlueprint> builder)
    {
        builder.ToTable("PlanningRunBlueprints");

        builder.HasKey(blueprint => blueprint.RunId);
        builder.Property(blueprint => blueprint.RunId)
            .HasConversion(id => id.Value, value => new PlanningRunId(value))
            .ValueGeneratedNever();
        builder.HasOne<PlanningRun>()
            .WithOne()
            .HasForeignKey<StoredPlanningBlueprint>(blueprint => blueprint.RunId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.Property(blueprint => blueprint.OwnerId)
            .HasConversion(id => id.Value, value => new UserId(value))
            .IsRequired();
        builder.HasIndex(blueprint => blueprint.OwnerId);

        builder.Property(blueprint => blueprint.ProposedJson).HasColumnType("jsonb").IsRequired();
        builder.Property(blueprint => blueprint.ApprovedJson).HasColumnType("jsonb");
        builder.Property(blueprint => blueprint.ApprovedAt);
        builder.Property(blueprint => blueprint.CreatedAt).IsRequired();
    }
}
