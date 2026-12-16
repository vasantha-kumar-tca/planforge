using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PlanForge.Domain.Ownership;
using PlanForge.Domain.Projects;

namespace PlanForge.Infrastructure.Persistence.Configurations;

internal sealed class ProjectConfiguration : IEntityTypeConfiguration<Project>
{
    public void Configure(EntityTypeBuilder<Project> builder)
    {
        // Backstop for the Domain rule: the database refuses a duration written around it.
        builder.ToTable("Projects", table =>
            table.HasCheckConstraint("CK_Projects_DurationWeeks", "\"DurationWeeks\" > 0"));

        builder.HasKey(project => project.Id);
        builder.Property(project => project.Id)
            .HasConversion(id => id.Value, value => new ProjectId(value))
            .ValueGeneratedNever();

        builder.Property(project => project.OwnerId)
            .HasConversion(id => id.Value, value => new UserId(value))
            .IsRequired();
        builder.HasIndex(project => project.OwnerId);

        builder.Property(project => project.Name)
            .HasMaxLength(ProjectLimits.MaxNameLength)
            .IsRequired();
        builder.Property(project => project.DurationWeeks).IsRequired();
        builder.Property(project => project.CreatedAt).IsRequired();
        builder.Property(project => project.UpdatedAt).IsRequired();
    }
}
