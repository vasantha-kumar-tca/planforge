using PlanForge.Agents.Abstractions.Matching;
using PlanForge.Agents.Abstractions.Planning;
using PlanForge.Agents.Analysis;

namespace PlanForge.Agents.Workflow;

// Messages between the executors. They are internal, plain data, and part of the checkpoint, so each one
// must serialise to JSON and back. Nothing here carries a type of the host.

/// <summary>What every executor needs to know about the run. Written once by the start step, kept in the checkpoint.</summary>
/// <param name="Project">The run's document snapshot.</param>
/// <param name="TotalChunks">How many chunks the snapshot has.</param>
/// <param name="ProjectWeeks">The project's length in weeks, for the allocator.</param>
/// <param name="Policy">The limits of the task verifier and the allocator.</param>
/// <param name="Scope">The part of the pool the run reads. A checkpoint written before scopes existed has none, which reads as the whole pool.</param>
internal sealed record RunContext(ProjectRef Project, int TotalChunks, int ProjectWeeks, AllocationPolicy Policy, PlanningPoolScope? Scope = null)
{
    /// <summary>The run's scope, the whole pool when none was recorded.</summary>
    public PlanningPoolScope EffectiveScope => Scope ?? PlanningPoolScope.EntirePool;
}

/// <summary>Asks the Intake Checker to judge whether the documents describe something to build. Sent by the start step, and again by a retry.</summary>
internal sealed record IntakeCheckRequest;

/// <summary>The documents cannot be planned as they are. The workflow yields it as its output and ends.</summary>
/// <param name="Reason">Why the run stops.</param>
/// <param name="Summary">What the documents seem to ask for, cleaned and capped by C#.</param>
/// <param name="Questions">The cleaned questions, two to five.</param>
internal sealed record IntakeClarification(ClarificationReason Reason, string Summary, IReadOnlyList<string> Questions);

/// <summary>Asks the batcher for the next batch, or for a second try of failed chunks.</summary>
/// <param name="After">Read the next chunks strictly after this position. Ignored when <paramref name="RetryChunks"/> is not empty.</param>
/// <param name="RetryChunks">Chunks that failed once and are sent again; empty for a normal batch.</param>
internal sealed record ChunkBatchRequest(ChunkPosition After, IReadOnlyList<RequirementsChunk> RetryChunks);

/// <summary>The chunks one worker analyses in turn.</summary>
/// <param name="Slot">The worker, from 0 to K minus 1. Empty slices are sent too, so the barrier always completes.</param>
/// <param name="Chunks">The chunks, in order.</param>
internal sealed record ChunkSlice(int Slot, IReadOnlyList<RequirementsChunk> Chunks);

/// <summary>A chunk that could not be analysed, with its input so it can be sent again.</summary>
/// <param name="Chunk">The chunk itself.</param>
/// <param name="Reason">Why it failed, for the log. Never contains document text.</param>
internal sealed record ChunkFailure(RequirementsChunk Chunk, string Reason);

/// <summary>What one worker made of its slice.</summary>
/// <param name="Slot">The worker.</param>
/// <param name="Findings">The verified findings of every chunk that succeeded, one entry per chunk.</param>
/// <param name="Failures">The chunks that failed.</param>
internal sealed record ChunkEvidence(int Slot, IReadOnlyList<ChunkFindings> Findings, IReadOnlyList<ChunkFailure> Failures);

/// <summary>Every chunk has been analysed.</summary>
/// <param name="Findings">The verified findings of all chunks.</param>
internal sealed record AnalysisComplete(IReadOnlyList<ChunkFindings> Findings);

/// <summary>
/// A step of the workflow failed in an expected way. The failure step keeps it and offers a retry. Exactly one of
/// <paramref name="Batch"/>, <paramref name="Digest"/>, <paramref name="TaskInput"/> and <paramref name="IntakeCheck"/> is set, and says what a retry sends again.
/// </summary>
/// <param name="Stage">The step that failed.</param>
/// <param name="Code">The reason.</param>
/// <param name="Message">A message a person can read. Never contains document text.</param>
/// <param name="Batch">Retry the analysis: the failed chunks to send again.</param>
/// <param name="Digest">Retry the Solution Architect with this digest.</param>
/// <param name="TaskInput">Retry the Task Decomposer with this input.</param>
/// <param name="IntakeCheck">Retry the scope check.</param>
internal sealed record RunFailureRequest(
    PlanningStage Stage,
    FailureCode Code,
    string Message,
    ChunkBatchRequest? Batch,
    RequirementsDigest? Digest,
    TaskBreakdownRequest? TaskInput = null,
    IntakeCheckRequest? IntakeCheck = null);

/// <summary>The blueprint is approved: asks the Task Decomposer to break it into tasks.</summary>
/// <param name="Blueprint">The approved blueprint.</param>
/// <param name="Digest">What the documents ask for. Untrusted text inside.</param>
internal sealed record TaskBreakdownRequest(TechBlueprint Blueprint, RequirementsDigest Digest);

/// <summary>The tasks are verified: asks the allocator to assign them.</summary>
/// <param name="Blueprint">The approved blueprint.</param>
/// <param name="Epics">The epics.</param>
/// <param name="Stories">The stories, each in one epic.</param>
/// <param name="Tasks">The verified tasks, with ids and dependencies assigned by C#.</param>
internal sealed record TaskBreakdown(
    TechBlueprint Blueprint, IReadOnlyList<PlanEpic> Epics, IReadOnlyList<PlanStory> Stories, IReadOnlyList<PlanTask> Tasks);

/// <summary>The blueprint is verified and waits for the user. It goes to the review port, which pauses the run.</summary>
/// <param name="Blueprint">The proposed blueprint.</param>
internal sealed record BlueprintReviewRequest(TechBlueprint Blueprint);

/// <summary>Offers the host a retry of a failed step. It goes to the retry port, which pauses the run.</summary>
/// <param name="Stage">The step that failed.</param>
/// <param name="Code">The reason.</param>
/// <param name="Message">A message a person can read.</param>
internal sealed record RetryOffer(PlanningStage Stage, FailureCode Code, string Message);

/// <summary>The answer of the host to a <see cref="RetryOffer"/>: run the failed step again.</summary>
internal sealed record RetryAccepted;

/// <summary>
/// What the collector keeps between rounds. It is saved in every checkpoint, so a restart continues from the
/// last finished round.
/// </summary>
internal sealed class CollectorState
{
    /// <summary>How many workers have reported in the current round.</summary>
    public int ReceivedInRound { get; set; }

    /// <summary>How many chunks the current round carried, successful or not.</summary>
    public int ChunksInRound { get; set; }

    /// <summary>The last chunk position any worker reported; the next batch starts after it.</summary>
    public ChunkPosition After { get; set; } = ChunkPosition.Start;

    /// <summary>Whether the second try of failed chunks has been started.</summary>
    public bool RetryPassStarted { get; set; }

    /// <summary>The verified findings so far, one entry per analysed chunk.</summary>
    public List<ChunkFindings> Findings { get; set; } = [];

    /// <summary>The chunks that failed in the pass in progress.</summary>
    public List<ChunkFailure> Failures { get; set; } = [];
}
