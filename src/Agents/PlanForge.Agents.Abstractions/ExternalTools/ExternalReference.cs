namespace PlanForge.Agents.Abstractions.ExternalTools;

/// <summary>A page an external tool returned and an agent cited. C# kept it because the URL appeared in a tool result of the same agent step.</summary>
/// <param name="SourceName">The source that returned the page, for example MicrosoftLearn.</param>
/// <param name="Title">The page title, or the URL when the model gave none.</param>
/// <param name="Url">The page address; always <c>https</c>.</param>
public sealed record ExternalReference(string SourceName, string Title, Uri Url);
