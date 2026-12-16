using PlanForge.Domain.Projects;

namespace PlanForge.Application.Contracts.Models.Projects;

/// <summary>A project and how many documents it has, so the list needs no query per project.</summary>
public sealed record ProjectListing(Project Project, int DocumentCount);
