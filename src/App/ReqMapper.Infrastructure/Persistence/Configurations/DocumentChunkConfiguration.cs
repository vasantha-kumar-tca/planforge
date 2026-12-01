using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ReqMapper.Domain.Documents;
using ReqMapper.Domain.Ownership;

namespace ReqMapper.Infrastructure.Persistence.Configurations;

/// <summary>
/// A chunk belongs to its document by ID only (no navigation), and carries its own owner so the
/// owner filter needs no join (ADR 0012). The database deletes a document's chunks with it.
/// </summary>
internal sealed class DocumentChunkConfiguration : IEntityTypeConfiguration<DocumentChunk>
{
    // Chunks saved before sections were recorded get an empty list, which the model reads as "only Location is known".
    private const string EmptySectionsSql = "'[]'::jsonb";

    // Records compare by value, so two lists are the same when their sections are, in order.
    private static readonly ValueComparer<IReadOnlyList<ChunkSection>> _sectionsComparer = new(
        (left, right) => left == null ? right == null : right != null && left.SequenceEqual(right),
        sections => sections.Aggregate(0, (hash, section) => HashCode.Combine(hash, section)),
        sections => sections.ToList());

    public void Configure(EntityTypeBuilder<DocumentChunk> builder)
    {
        builder.ToTable("DocumentChunks");

        builder.Property(chunk => chunk.DocumentId)
            .HasConversion(id => id.Value, value => new DocumentId(value));
        builder.HasKey(chunk => new { chunk.DocumentId, chunk.Index });
        builder.HasOne<RequirementsDocument>()
            .WithMany()
            .HasForeignKey(chunk => chunk.DocumentId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.Property(chunk => chunk.OwnerId)
            .HasConversion(id => id.Value, value => new UserId(value))
            .IsRequired();
        builder.HasIndex(chunk => chunk.OwnerId);

        builder.Property(chunk => chunk.Text).IsRequired();

        builder.ComplexProperty(chunk => chunk.Location, location =>
        {
            location.Property(l => l.HeadingPath).HasColumnName("HeadingPath").HasMaxLength(SourceLocation.MaxHeadingPathLength);
            location.Property(l => l.StartLine).HasColumnName("StartLine").IsRequired();
            location.Property(l => l.EndLine).HasColumnName("EndLine").IsRequired();
            location.Property(l => l.PageNumber).HasColumnName("PageNumber");
            location.Property(l => l.SlideNumber).HasColumnName("SlideNumber");
        });

        // One jsonb column: the sections are always read together with their chunk and never queried alone.
        builder.Property(chunk => chunk.Sections)
            .HasColumnType("jsonb")
            .HasConversion(
                sections => JsonSerializer.Serialize(sections, (JsonSerializerOptions?)null),
                json => JsonSerializer.Deserialize<List<ChunkSection>>(json, (JsonSerializerOptions?)null) ?? new List<ChunkSection>(),
                _sectionsComparer)
            .HasDefaultValueSql(EmptySectionsSql)
            .IsRequired();
    }
}
