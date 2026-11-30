using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ReqMapper.Domain.Documents;
using ReqMapper.Domain.Ownership;
using ReqMapper.Domain.Projects;

namespace ReqMapper.Infrastructure.Persistence.Configurations;

/// <summary>
/// The document row is also the ingestion job (ADR 0026). The project is referenced by its ID
/// only: no navigation between the aggregates. The database deletes a project's documents with it.
/// </summary>
internal sealed class RequirementsDocumentConfiguration : IEntityTypeConfiguration<RequirementsDocument>
{
    private const int EnumTextMaxLength = 20;
    private const int FailureCodeMaxLength = 100;
    private const int FailureMessageMaxLength = 1000;

    public void Configure(EntityTypeBuilder<RequirementsDocument> builder)
    {
        builder.ToTable("RequirementsDocuments");

        builder.HasKey(document => document.Id);
        builder.Property(document => document.Id)
            .HasConversion(id => id.Value, value => new DocumentId(value))
            .ValueGeneratedNever();

        builder.Property(document => document.OwnerId)
            .HasConversion(id => id.Value, value => new UserId(value))
            .IsRequired();
        builder.HasIndex(document => document.OwnerId);

        builder.Property(document => document.ProjectId)
            .HasConversion(id => id.Value, value => new ProjectId(value))
            .IsRequired();
        builder.HasIndex(document => document.ProjectId);
        builder.HasOne<Project>()
            .WithMany()
            .HasForeignKey(document => document.ProjectId)
            .OnDelete(DeleteBehavior.Cascade);

        // Reading a name back runs it through the Domain's cleaning again, which leaves a clean name unchanged.
        builder.Property(document => document.DisplayFileName)
            .HasConversion(name => name.Value, value => DisplayFileName.Create(value))
            .HasMaxLength(DisplayFileName.MaxLength)
            .IsRequired();

        // Enums are stored as text so the table stays readable and reordering an enum cannot change its meaning.
        builder.Property(document => document.Source).HasConversion<string>().HasMaxLength(EnumTextMaxLength).IsRequired();
        builder.Property(document => document.Format).HasConversion<string>().HasMaxLength(EnumTextMaxLength);
        builder.Property(document => document.Status).HasConversion<string>().HasMaxLength(EnumTextMaxLength).IsRequired();

        builder.Property(document => document.SizeBytes).IsRequired();
        builder.Property(document => document.ProcessingAttempts).IsRequired();
        builder.Property(document => document.ChunkCount);

        builder.ComplexProperty(document => document.Failure, failure =>
        {
            failure.Property(f => f.Code).HasColumnName("FailureCode").HasMaxLength(FailureCodeMaxLength);
            failure.Property(f => f.Message).HasColumnName("FailureMessage").HasMaxLength(FailureMessageMaxLength);
        });

        builder.Property(document => document.CreatedAt).IsRequired();
        builder.Property(document => document.UpdatedAt).IsRequired();
        builder.Ignore(document => document.IsFinished);
    }
}
