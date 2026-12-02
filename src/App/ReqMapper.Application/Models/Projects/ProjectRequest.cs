namespace ReqMapper.Application.Models.Projects;

/// <summary>The body to create or replace a project. A missing value is reported as a field message, not a binding error.</summary>
public sealed record ProjectRequest(string? Name, int? DurationWeeks);
