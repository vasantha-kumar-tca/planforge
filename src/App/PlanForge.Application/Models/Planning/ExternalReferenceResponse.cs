namespace PlanForge.Application.Models.Planning;

/// <summary>
/// A documentation page an agent cited and C# verified an external tool returned. <paramref name="SourceName"/> names the
/// source, for example MicrosoftLearn; <paramref name="SourceDisplayName"/> is the same name for people, "Microsoft Learn".
/// </summary>
public sealed record ExternalReferenceResponse(string SourceName, string SourceDisplayName, string Title, string Url);
