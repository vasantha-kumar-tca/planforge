namespace PlanForge.Application.Contracts.Models.Planning;

/// <summary>What an external tool does, so the client can word a call line: look something up, read a page, or something else.</summary>
public enum ExternalToolKind
{
    Search,
    Fetch,
    Other,
}
