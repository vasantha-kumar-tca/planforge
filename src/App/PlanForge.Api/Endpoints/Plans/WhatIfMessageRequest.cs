namespace PlanForge.Api.Endpoints.Plans;

/// <summary>The body of a What-If parse: the sentence the user wrote. A missing value is passed on as empty, which the use case rejects.</summary>
internal sealed record WhatIfMessageRequest(string? Message);
