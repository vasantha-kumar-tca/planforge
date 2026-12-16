namespace PlanForge.Infrastructure.Ai.Options;

/// <summary>How an endpoint supports structured output (ADR 0010).</summary>
public enum StructuredOutputSupport
{
    /// <summary>Native <c>response_format: json_schema</c>.</summary>
    JsonSchema,

    /// <summary>Only <c>response_format: json_object</c>; the schema goes into the system message.</summary>
    JsonObject,

    /// <summary>No response format at all; the schema goes into the system message.</summary>
    None,
}
