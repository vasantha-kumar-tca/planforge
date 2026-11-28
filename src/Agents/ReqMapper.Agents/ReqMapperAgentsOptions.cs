namespace ReqMapper.Agents;

/// <summary>
/// Settings of the agents library. The host binds them to the <see cref="SectionName"/> configuration
/// section. They are separate from <c>Llm:Agents</c>, which is the host's model-per-agent routing.
/// </summary>
public sealed class ReqMapperAgentsOptions
{
    /// <summary>The configuration section the host binds these options to.</summary>
    public const string SectionName = "ReqMapperAgents";

    /// <summary>
    /// How many times an agent step may ask the model to correct an unusable answer before the step
    /// fails. Zero turns repair off. The default is 1.
    /// </summary>
    public int MaxRepairAttempts { get; set; } = 1;

    /// <summary>
    /// The most distinct skill names one alias suggestion run sends to the model. Names beyond the limit
    /// are not considered in that run. The default is 200.
    /// </summary>
    public int MaxSuggestionInputSkills { get; set; } = 200;

    /// <summary>
    /// Replaces an agent's embedded prompt for an experiment, without a code change. The key is the agent name
    /// (a constant of <c>AgentNames</c>) and the value is the full prompt text, with the same <c>{{placeholders}}</c>
    /// as the embedded prompt it replaces.
    /// </summary>
    public IDictionary<string, string> PromptOverrides { get; } = new Dictionary<string, string>(StringComparer.Ordinal);
}
