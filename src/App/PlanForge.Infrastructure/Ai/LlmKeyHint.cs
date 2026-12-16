using PlanForge.Infrastructure.Ai.Options;

namespace PlanForge.Infrastructure.Ai;

/// <summary>The one place that says where an endpoint's API key is set, so the validator and the startup warning agree.</summary>
internal static class LlmKeyHint
{
    private const string ApiProjectPath = "src/App/PlanForge.Api";

    /// <summary>The configuration path of an endpoint's key, such as <c>Llm:Endpoints:LiteLlm:ApiKey</c>.</summary>
    public static string KeyPath(string endpointName) =>
        $"{LlmOptions.SectionName}:{nameof(LlmOptions.Endpoints)}:{endpointName}:{nameof(LlmEndpointOptions.ApiKey)}";

    /// <summary>How to set that key: the user-secrets command and the matching environment variable.</summary>
    public static string HowToSet(string endpointName)
    {
        string path = KeyPath(endpointName);

        return $"Set it with dotnet user-secrets set \"{path}\" \"<key>\" --project {ApiProjectPath}, " +
            $"or the {path.Replace(":", "__", StringComparison.Ordinal)} environment variable.";
    }

    /// <summary>The warning text when no key is set: each used endpoint's key path with how to set it.</summary>
    public static string HowToSetAll(IReadOnlyList<string> endpointNames) =>
        endpointNames.Count == 0
            ? $"Define an endpoint and a model profile under {LlmOptions.SectionName} and set the endpoint's ApiKey (see README)."
            : string.Join(" ", endpointNames.Select(name => $"{KeyPath(name)}: {HowToSet(name)}"));
}
