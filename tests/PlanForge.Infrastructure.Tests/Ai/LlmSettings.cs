using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;
using PlanForge.Infrastructure.Ai.Options;

namespace PlanForge.Infrastructure.Tests.Ai;

/// <summary>
/// Flat configuration keys for the <c>Llm</c> section, the way user secrets and environment variables
/// provide them (ADR 0030). Starts from a valid two-endpoint setup; tests change or remove single keys.
/// </summary>
internal sealed class LlmSettings
{
    public const string PrimaryKey = "primary-secret-key-value";
    public const string SecondaryKey = "secondary-secret-key-value";
    public const string PrimaryBaseUrl = "https://primary.example.test/v1/";
    public const string SecondaryBaseUrl = "https://secondary.example.test/v1/";

    private readonly Dictionary<string, string?> _values;

    private LlmSettings(Dictionary<string, string?> values) => _values = values;

    /// <summary>
    /// Two endpoints with a key each, a tool-calling profile on each (<c>Fast</c> on Primary, <c>Reasoning</c> on
    /// Secondary), a default chain Fast then Reasoning, and a route for one agent that reverses it.
    /// </summary>
    public static LlmSettings Valid() => new(new Dictionary<string, string?>
    {
        ["Llm:Endpoints:Primary:BaseUrl"] = PrimaryBaseUrl,
        ["Llm:Endpoints:Primary:ApiKey"] = PrimaryKey,
        ["Llm:Endpoints:Secondary:BaseUrl"] = SecondaryBaseUrl,
        ["Llm:Endpoints:Secondary:ApiKey"] = SecondaryKey,
        ["Llm:Models:Fast:Endpoint"] = "Primary",
        ["Llm:Models:Fast:ModelId"] = "primary-model",
        ["Llm:Models:Fast:ToolCalling"] = "true",
        ["Llm:Models:Reasoning:Endpoint"] = "Secondary",
        ["Llm:Models:Reasoning:ModelId"] = "secondary-model",
        ["Llm:Models:Reasoning:ToolCalling"] = "true",
        ["Llm:Default:Model"] = "Fast",
        ["Llm:Default:Fallbacks:0"] = "Reasoning",
        ["Llm:Agents:RequirementsAnalyst:Model"] = "Reasoning",
        ["Llm:Agents:RequirementsAnalyst:Fallbacks:0"] = "Fast",
    });

    /// <summary>Nothing under <c>Llm</c> except the checked-in sections.</summary>
    public static LlmSettings NotConfigured() => new([]);

    public LlmSettings With(string key, string? value)
    {
        _values[key] = value;
        return this;
    }

    public LlmSettings Without(string keyPrefix)
    {
        foreach (string key in _values.Keys.Where(key => key.StartsWith(keyPrefix, StringComparison.Ordinal)).ToList())
        {
            _values.Remove(key);
        }

        return this;
    }

    public IConfiguration ToConfiguration() => new ConfigurationBuilder().AddInMemoryCollection(_values).Build();

    public LlmOptions Bind() => ToConfiguration().GetSection(LlmOptions.SectionName).Get<LlmOptions>() ?? new LlmOptions();

    public ValidateOptionsResult Validate() => new LlmOptionsValidator().Validate(null, Bind());
}
