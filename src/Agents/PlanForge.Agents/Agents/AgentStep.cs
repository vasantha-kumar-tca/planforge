using System.Text.Json.Serialization.Metadata;
using Microsoft.Extensions.AI;
using PlanForge.Agents.Abstractions.ExternalTools;
using PlanForge.Agents.Abstractions.Streaming;
using PlanForge.Agents.ExternalTools;

namespace PlanForge.Agents.Agents;

/// <summary>One model call, described: who asks, with which client, and what shape the answer must have.</summary>
/// <typeparam name="TOutput">The internal record the model's JSON answer is read into.</typeparam>
/// <param name="AgentName">The agent's name from <c>AgentNames</c>. It is also the MAF agent ID.</param>
/// <param name="ChatClient">The client the resolver found for the agent.</param>
/// <param name="Instructions">The system prompt, from the prompt library. Never contains untrusted data.</param>
/// <param name="UserMessage">The user message, which carries the untrusted data in delimited blocks.</param>
/// <param name="OutputType">The strict serialisation metadata of <typeparamref name="TOutput"/>.</param>
internal sealed record AgentStep<TOutput>(
    string AgentName,
    IChatClient ChatClient,
    string Instructions,
    string UserMessage,
    JsonTypeInfo<TOutput> OutputType)
    where TOutput : class
{
    /// <summary>The in-process tools the agent may call. Empty for agents that have none.</summary>
    public IReadOnlyList<AITool> Tools { get; init; } = [];

    /// <summary>
    /// The paths of the string properties of the answer to stream as draft text, for example <c>epics.title</c> (property
    /// names from the root, array levels left out). Empty streams nothing.
    /// </summary>
    public IReadOnlyList<string> StreamedFields { get; init; } = [];

    /// <summary>
    /// Receives the draft text of <see cref="StreamedFields"/>. When it is <see langword="null"/> (or no field is named) the
    /// runner asks for the whole answer and makes no streaming call.
    /// </summary>
    public IAgentTextSink? TextSink { get; init; }

    /// <summary>Receives one report per external tool call of the step, for display. When it is <see langword="null"/> nothing is reported.</summary>
    public IExternalToolCallSink? CallSink { get; init; }

    /// <summary>
    /// The number of the step's first external call. A caller that runs the same agent step again (a repair round) continues after
    /// the calls of the rounds before, so a call number stays unique for the agent within the stage.
    /// </summary>
    public int FirstCallNumber { get; init; } = 1;

    /// <summary>How many external tool calls the step may make. <see langword="null"/> means the configured base (<c>MaxCallsPerStep</c>); the Solution Architect sets a scaled number (ADR 0068).</summary>
    public int? ExternalCallBudget { get; init; }
}

/// <summary>What an agent step produced.</summary>
/// <typeparam name="TOutput">The output record.</typeparam>
/// <param name="Output">The usable answer, or <see langword="null"/> when none was produced.</param>
/// <param name="Problem">Why the last answer was unusable, or <see langword="null"/> on success.</param>
internal sealed record AgentStepResult<TOutput>(TOutput? Output, string? Problem)
    where TOutput : class
{
    /// <summary>The external tool calls the step made, for the verifier that checks citations. Empty when the agent has no external tools.</summary>
    internal IReadOnlyList<ExternalToolCallRecord> ExternalCalls { get; init; } = [];

    /// <summary>Whether a configured external source was unreachable or any external call failed, so the agent worked without it.</summary>
    public bool ExternalToolsUnavailable { get; init; }

    /// <summary>What the external tools did in the step, counted from the ledger. <see langword="null"/> when the agent got no tools and no source was unavailable.</summary>
    public ExternalToolUsage? Usage { get; init; }

    public bool Succeeded => Output is not null;
}
