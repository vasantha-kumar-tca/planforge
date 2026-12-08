namespace ReqMapper.Application.Models.Planning;

/// <summary>A documentation page an agent cited and C# verified an external tool returned. <paramref name="SourceName"/> names the source, for example MicrosoftLearn.</summary>
public sealed record ExternalReferenceResponse(string SourceName, string Title, string Url);
