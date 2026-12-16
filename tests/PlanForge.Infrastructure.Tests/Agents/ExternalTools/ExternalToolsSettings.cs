using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;
using PlanForge.Agents.Abstractions;
using PlanForge.Infrastructure.Agents.ExternalTools;
using PlanForge.Infrastructure.Ai.Options;
using PlanForge.Infrastructure.Tests.Ai;

namespace PlanForge.Infrastructure.Tests.Agents.ExternalTools;

/// <summary>
/// Flat configuration keys for the <c>ExternalTools</c> section. Starts from one valid server that grants both
/// external-tool agents the Learn search tool; tests change single keys.
/// </summary>
internal sealed class ExternalToolsSettings
{
    public const string Server = "Docs";
    public const string SearchTool = "docs_search";
    public const string AllowedHost = "docs.example.test";

    private readonly Dictionary<string, string?> _values = new()
    {
        [$"ExternalTools:Servers:{Server}:Url"] = "https://docs.example.test/mcp",
        [$"ExternalTools:Servers:{Server}:AllowedUrlHosts:0"] = AllowedHost,
        [$"ExternalTools:Servers:{Server}:Agents:{AgentNames.SolutionArchitect}:0"] = SearchTool,
        [$"ExternalTools:Servers:{Server}:Agents:{AgentNames.GapRiskReviewer}:0"] = SearchTool,
    };

    private LlmSettings _llm = LlmSettings.Valid();

    public static ExternalToolsSettings Valid() => new();

    public static string ServerKey(string name) => $"ExternalTools:Servers:{name}";

    public ExternalToolsSettings With(string key, string? value)
    {
        _values[key] = value;
        return this;
    }

    public ExternalToolsSettings WithServer(string setting, string? value) => With($"{ServerKey(Server)}:{setting}", value);

    public ExternalToolsSettings Without(string keyPrefix)
    {
        foreach (string key in _values.Keys.Where(key => key.StartsWith(keyPrefix, StringComparison.Ordinal)).ToList())
        {
            _values.Remove(key);
        }

        return this;
    }

    public ExternalToolsSettings WithLlm(Func<LlmSettings, LlmSettings> change)
    {
        _llm = change(_llm);
        return this;
    }

    public IConfiguration ToConfiguration() => new ConfigurationBuilder().AddInMemoryCollection(_values).Build();

    public ExternalToolsOptions Bind() =>
        new ConfigurationBuilder().AddInMemoryCollection(_values).Build()
            .GetSection(ExternalToolsOptions.SectionName).Get<ExternalToolsOptions>() ?? new ExternalToolsOptions();

    public ValidateOptionsResult Validate() =>
        new ExternalToolsOptionsValidator(Options.Create<LlmOptions>(_llm.Bind())).Validate(null, Bind());
}
