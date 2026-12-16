namespace PlanForge.Application.Contracts.Models.Integrations;

/// <summary>Why an external tool server could not be reached. A category only: never exception text.</summary>
public enum ExternalToolFailureKind
{
    Timeout,
    Refused,
    HttpError,
    Other,
}
