namespace PlanForge.Application.Models.WhatIf;

/// <summary>Reads a sentence into changes and previews them against a version.</summary>
public sealed record ParseWhatIfCommand(Guid ProjectId, Guid VersionId, string? Message);
