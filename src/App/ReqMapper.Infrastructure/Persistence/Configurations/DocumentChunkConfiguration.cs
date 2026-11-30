using Microsoft.EntityFrameworkCore;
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
    }
}
