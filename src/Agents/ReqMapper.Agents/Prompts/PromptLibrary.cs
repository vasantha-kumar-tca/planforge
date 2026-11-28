using System.Reflection;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Options;

namespace ReqMapper.Agents.Prompts;

/// <summary>
/// Loads an agent's prompt, the embedded <c>Prompts/&lt;AgentName&gt;.md</c> file or the host's override from
/// <see cref="ReqMapperAgentsOptions.PromptOverrides"/>, and fills its <c>{{name}}</c> placeholders.
/// </summary>
/// <remarks>
/// Placeholders carry inputs the host or code decides (a count, a limit), never untrusted text: untrusted data
/// goes into the user message in a delimited block. A placeholder without a value fails fast.
/// </remarks>
internal sealed partial class PromptLibrary(IOptions<ReqMapperAgentsOptions> options)
{
    private static readonly Assembly _assembly = typeof(PromptLibrary).Assembly;

    public string Render(string agentName, IReadOnlyDictionary<string, string> values)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(agentName);
        ArgumentNullException.ThrowIfNull(values);

        string template = Load(agentName);
        string[] missing = [.. PlaceholderPattern().Matches(template).Select(match => match.Groups[1].Value).Where(name => !values.ContainsKey(name)).Distinct()];

        if (missing.Length > 0)
        {
            throw new InvalidOperationException(
                $"The prompt of agent '{agentName}' has placeholders without a value: {string.Join(", ", missing)}.");
        }

        return PlaceholderPattern().Replace(template, match => values[match.Groups[1].Value]);
    }

    private string Load(string agentName)
    {
        if (options.Value.PromptOverrides.TryGetValue(agentName, out string? overridden))
        {
            return overridden;
        }

        string resourceName = $"{typeof(PromptLibrary).Namespace}.{agentName}.md";
        using Stream stream = _assembly.GetManifestResourceStream(resourceName)
            ?? throw new InvalidOperationException($"No embedded prompt '{resourceName}' exists for agent '{agentName}'.");
        using StreamReader reader = new(stream);

        return reader.ReadToEnd();
    }

    [GeneratedRegex(@"\{\{(\w+)\}\}")]
    private static partial Regex PlaceholderPattern();
}
