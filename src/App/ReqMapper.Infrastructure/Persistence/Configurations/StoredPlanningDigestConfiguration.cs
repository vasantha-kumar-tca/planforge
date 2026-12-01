using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ReqMapper.Domain.Ownership;
using ReqMapper.Domain.Planning;
using ReqMapper.Infrastructure.Persistence.Planning;

namespace ReqMapper.Infrastructure.Persistence.Configurations;

/// <summary>One digest per run, stored as <c>jsonb</c>. The database deletes it with its run.</summary>
internal sealed class StoredPlanningDigestConfiguration : IEntityTypeConfiguration<StoredPlanningDigest>
{
    public void Configure(EntityTypeBuilder<StoredPlanningDigest> builder)
    {
        builder.ToTable("PlanningRunDigests");

        builder.HasKey(digest => digest.RunId);
        builder.Property(digest => digest.RunId)
            .HasConversion(id => id.Value, value => new PlanningRunId(value))
            .ValueGeneratedNever();
        builder.HasOne<PlanningRun>()
            .WithOne()
            .HasForeignKey<StoredPlanningDigest>(digest => digest.RunId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.Property(digest => digest.OwnerId)
            .HasConversion(id => id.Value, value => new UserId(value))
            .IsRequired();
        builder.HasIndex(digest => digest.OwnerId);

        builder.Property(digest => digest.Json).HasColumnType("jsonb").IsRequired();
        builder.Property(digest => digest.CreatedAt).IsRequired();
    }
}
