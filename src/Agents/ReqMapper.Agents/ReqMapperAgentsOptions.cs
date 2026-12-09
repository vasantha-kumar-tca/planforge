using ReqMapper.Agents.Abstractions.WhatIf;
using ReqMapper.Agents.ExternalTools;

namespace ReqMapper.Agents;

/// <summary>
/// Settings of the agents library. The host binds them to the <see cref="SectionName"/> configuration
/// section. They are separate from <c>Llm:Agents</c>, which is the host's model-per-agent routing.
/// </summary>
public sealed class ReqMapperAgentsOptions
{
    /// <summary>The configuration section the host binds these options to.</summary>
    public const string SectionName = "ReqMapperAgents";

    /// <summary>The smallest allowed <see cref="MapParallelism"/>.</summary>
    public const int MinMapParallelism = 1;

    /// <summary>The largest allowed <see cref="MapParallelism"/>.</summary>
    public const int MaxMapParallelism = 16;

    /// <summary>The smallest allowed <see cref="MapBatchSizePerWorker"/>.</summary>
    public const int MinMapBatchSizePerWorker = 1;

    /// <summary>The largest allowed <see cref="MapBatchSizePerWorker"/>.</summary>
    public const int MaxMapBatchSizePerWorker = 10;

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
    /// The most changes one What-If message may describe; an answer with more is rejected. Between 1 and
    /// <see cref="WhatIfParseLimits.MaxChanges"/>, the limit a host also applies to what it checks and applies. The default is 10.
    /// </summary>
    public int MaxWhatIfChanges { get; set; } = WhatIfParseLimits.MaxChanges;

    /// <summary>
    /// How many chunks the Requirements Analyst reads at the same time in one planning run. The library
    /// never reads this value itself: a run uses the parallelism carried by <c>StartPlanning</c> and
    /// <c>ResumePlanning</c>. The host reads this option to choose that value for a new run, then stores
    /// it with the run, so changing it affects only runs started afterwards. Between
    /// <see cref="MinMapParallelism"/> and <see cref="MaxMapParallelism"/>. The default is 4.
    /// </summary>
    public int MapParallelism { get; set; } = 4;

    /// <summary>
    /// How many chunks each parallel Analyst worker reads per batch. A checkpoint is made after every batch,
    /// so a restart repeats at most one batch of <see cref="MapParallelism"/> times this many chunks.
    /// Between <see cref="MinMapBatchSizePerWorker"/> and <see cref="MaxMapBatchSizePerWorker"/>. The default is 2.
    /// </summary>
    public int MapBatchSizePerWorker { get; set; } = 2;

    /// <summary>
    /// The fewest characters a quote must have to count as evidence. Shorter quotes are dropped. The
    /// default is 12.
    /// </summary>
    public int MinQuoteCharacters { get; set; } = 12;

    /// <summary>
    /// The most characters a quote may have to count as evidence. Longer quotes are dropped. The default
    /// is 600.
    /// </summary>
    public int MaxQuoteCharacters { get; set; } = 600;

    /// <summary>The shortest time between two updates of streamed draft text. A line that closes is sent at once. The default is 250 ms.</summary>
    public TimeSpan StreamedTextInterval { get; set; } = TimeSpan.FromMilliseconds(250);

    /// <summary>The swap suggestions chat: how much of the pool the model sees.</summary>
    public SwapSuggesterOptions SwapSuggester { get; init; } = new();

    /// <summary>The blueprint discussion: how much of the pool and the documents the model sees.</summary>
    public BlueprintAdvisorOptions BlueprintAdvisor { get; init; } = new();

    /// <summary>The scope check that runs first in every planning run (ADR 0053).</summary>
    public IntakeCheckOptions IntakeCheck { get; init; } = new();

    /// <summary>The limits on external tool calls: time, number and size. They apply only when the host registers an <c>IExternalToolSource</c> with tools.</summary>
    public ExternalToolLimitsOptions ExternalTools { get; init; } = new();

    /// <summary>
    /// Replaces an agent's embedded prompt for an experiment, without a code change. The key is the agent name
    /// (a constant of <c>AgentNames</c>) and the value is the full prompt text, with the same <c>{{placeholders}}</c>
    /// as the embedded prompt it replaces.
    /// </summary>
    public IDictionary<string, string> PromptOverrides { get; } = new Dictionary<string, string>(StringComparer.Ordinal);
}
