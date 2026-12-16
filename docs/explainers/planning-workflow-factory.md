# PlanningWorkflowFactory explained

This page explains how the planning workflow is built and how it runs. The entry point is
[`PlanningWorkflowFactory.cs`](../../src/Agents/PlanForge.Agents/Workflow/PlanningWorkflowFactory.cs).
It describes the code as it is in the working tree on branch `feat/day5-allocator`.

It assumes you know C#. It explains only what is new: Microsoft Agent Framework (MAF) workflow
concepts and this project's own design.

Contents:

1. [The big picture](#1-the-big-picture)
2. [Glossary](#2-glossary)
3. [How an executor works](#3-how-an-executor-works)
4. [Chunks](#4-chunks)
5. [Where state lives: framework vs our code](#5-where-state-lives-framework-vs-our-code)
6. [The `Create` method](#6-the-create-method)
7. [The collaborators](#7-the-collaborators)
8. [A run, step by step](#8-a-run-step-by-step)
9. [Open points](#9-open-points)

---

## 1. The big picture

PlanForge turns a requirements document into a plan: a technology choice, tasks, and who does
which task. Some steps call a model. Some are plain C#. Some stop and wait for a person.

MAF describes such a job as a **workflow**: a graph of boxes (**executors**) joined by arrows
(**edges**). `PlanningWorkflowFactory` draws the graph and returns one `Workflow` object. It does
not run anything.

`PlanningWorkflowFacade`
([file](../../src/Agents/PlanForge.Agents/Workflow/PlanningWorkflowFacade.cs)) calls `Create`
**every time it opens a run**: start, resume after the blueprint review, retry, and resume after a
restart. The graph is never shared between runs, for two reasons from the code comments:
executors hold state, and a checkpoint only fits a graph of the same shape.

Rectangles are executors. Rounded boxes are request ports (pauses). Dashed arrows are failure paths.
K is the number of parallel analyst workers.

```mermaid
flowchart TD
    Start["PlanningStart<br/>count chunks, save run context"]
    Batcher["ChunkBatcher<br/>read next batch, deal out slices"]
    W["AnalystWorker 0 .. K-1<br/>LLM: read chunks in parallel<br/>C#: verify quotes"]
    Collector["EvidenceCollector<br/>fan-in barrier, decide what is next"]
    Reducer["EvidenceReducer<br/>C#: merge into a digest"]
    Architect["SolutionArchitect<br/>LLM proposes blueprint<br/>C# verifies"]
    ReviewPort(["BlueprintReview port<br/>PAUSE 1: user reviews blueprint"])
    Decision["BlueprintDecisionApplier<br/>C#: apply user swaps"]
    Decomposer["TaskDecomposer<br/>LLM proposes epics, stories, tasks<br/>C# verifies"]
    Allocator["CapacityAllocator<br/>C#: assign tasks within capacity"]
    Failure["RunFailure<br/>keeps the failed input"]
    RetryPort(["RetryOffer port<br/>PAUSE 2: host decides on retry"])

    OutDigest[/"output: RequirementsDigest"/]
    OutBlueprint[/"output: TechBlueprint (approved)"/]
    OutFailed[/"output: RunFailed (BlueprintInvalid)"/]
    OutPlan[/"output: PlanProposal (END)"/]

    Start --> Batcher
    Batcher -- "slice for worker i" --> W
    W -- "all K must report" --> Collector
    Collector -- "more chunks, or retry pass" --> Batcher
    Collector -- "all analysed" --> Reducer
    Collector -.-> Failure
    Reducer --> Architect
    Reducer --> OutDigest
    Architect --> ReviewPort
    Architect -.-> Failure
    ReviewPort --> Decision
    Decision --> Decomposer
    Decision --> OutBlueprint
    Decision --> OutFailed
    Decomposer --> Allocator
    Decomposer -.-> Failure
    Allocator --> OutPlan

    Failure --> RetryPort
    RetryPort -- "RetryAccepted" --> Failure
    Failure -- "failed chunks" --> Batcher
    Failure -- "digest" --> Architect
    Failure -- "task input" --> Decomposer
```

Reading notes:

- The run ends with a plan (`PlanProposal`), a failed decision (`RunFailed`), or a pause nobody
  answers. A pause is saved to the database. Nothing waits in memory.
- Pause 1 is the blueprint review. Pause 2 is the retry offer, raised only after an expected failure.
- Where `EvidenceCollector` and `RunFailure` send next depends on the **type** of the message. See
  [How routing works](#how-a-message-finds-the-next-executor).

---

## 2. Glossary

| Term | Meaning here |
|---|---|
| **Executor** | One box: a class that handles one message type, does work, sends messages on. |
| **Edge** | An arrow. A message an executor sends travels along its outgoing edges. |
| **Fan-out edge** | One sender, many targets. A selector picks which targets get each message. |
| **Fan-in barrier edge** | Many senders, one target. The target runs once every sender has sent. |
| **Superstep** | One round of the engine: deliver pending messages, run the receiving executors, wait for all of them. |
| **Workflow context** (`IWorkflowContext`) | The object an executor uses to send messages, yield output, raise events, and read or write state. |
| **RequestPort** | A box that pauses the run and asks the outside world a question. |
| **Checkpoint** | A saved snapshot of the run, taken at the end of a superstep. |
| **Chunk** | A slice of a requirements document, cut at upload time. See [Chunks](#4-chunks). |
| **Slice** | The chunks one worker handles in one round. |

---

## 3. How an executor works

All executors live in
[`Workflow/Executors/`](../../src/Agents/PlanForge.Agents/Workflow/Executors/). There is one class per
executor.

### What comes from MAF and what is ours

| Piece | Owner | Where you see it |
|---|---|---|
| `Executor<TInput>` base class (takes the executor ID in its constructor) | MAF | `PlanningStart`, `ChunkBatcher`, `AnalystWorker`, ... |
| Non-generic `Executor` base class, for several input types | MAF | `RunFailure` |
| `HandleAsync(message, context, cancellationToken)`: the method MAF calls | MAF contract, our body | every `Executor<TInput>` |
| `ConfigureProtocol` and `ProtocolBuilder`: `SendsMessage<T>()`, `YieldsOutput<T>()` | MAF | every executor |
| `ConfigureRoutes(...).AddHandler<T>(method)` | MAF | `RunFailure` only |
| `OnCheckpointingAsync` / `OnCheckpointRestoredAsync` hooks | MAF | `EvidenceCollector`, `RunFailure` |
| `IWorkflowContext` | MAF | the `context` parameter |
| Message records (`ChunkSlice`, `ChunkEvidence`, ...) | Ours, in [`Messages.cs`](../../src/Agents/PlanForge.Agents/Workflow/Messages.cs) | everywhere |
| Executor IDs and state keys | Ours, in [`PlanningTopology.cs`](../../src/Agents/PlanForge.Agents/Workflow/PlanningTopology.cs) | the base constructor call |
| The work inside each handler | Ours | the handler bodies |

No executor uses an attribute. No executor implements an interface itself. Everything comes from
the two base classes and the overrides above.

### How a handler receives a message

`Executor<ChunkSlice>` means: this executor handles `ChunkSlice` messages. When a `ChunkSlice`
arrives along an edge, MAF calls `HandleAsync(ChunkSlice message, IWorkflowContext context,
CancellationToken ct)`. The method returns `ValueTask`. It returns no value. Everything it produces
goes out through `context`.

### What a handler can do with the context

| Call | Effect | Used by |
|---|---|---|
| `SendMessageAsync(msg, targetId: null, ct)` | Queues `msg` for the next superstep. MAF delivers it along the outgoing edges. | most executors |
| `YieldOutputAsync(value, ct)` | Gives `value` to the code watching the run (the facade). It is not sent along edges. | reducer, decision step, allocator |
| `AddEventAsync(event, ct)` | Raises a side event, here `PlanningProgressEvent`, for observers. Not sent along edges. | every executor |
| `QueueStateUpdateAsync(key, value, scope, ct)` | Queues a state write. Without a scope name it is private to the executor. | start, reducer, architect, collector, failure |
| `ReadStateAsync<T>(key, scope, ct)` | Reads state. | `RunContexts.ReadAsync`, decision step, collector |

`targetId: null` means "no specific target": MAF routes by the graph's edges.

### Declaring what an executor sends

`ConfigureProtocol` lists the message types an executor sends and the output types it yields:

```csharp
protected override ProtocolBuilder ConfigureProtocol(ProtocolBuilder protocolBuilder) =>
    base.ConfigureProtocol(protocolBuilder).SendsMessage<ChunkSlice>();
```

The builder uses these lists when it validates the graph in `Build()`. An executor that yields output
must declare it, and the executor must be named in `WithOutputFrom(...)`. See the
[executors](https://learn.microsoft.com/en-us/agent-framework/concepts/workflows/executors) and
[builder](https://learn.microsoft.com/en-us/agent-framework/concepts/workflows/builder-and-execution)
docs.

### How a message finds the next executor

1. The sender calls `SendMessageAsync`. MAF holds the message until the superstep ends.
2. In the next superstep MAF routes each pending message along the sender's outgoing edges. The docs
   say routing is "based on type and conditions".
3. An executor receives only messages of the type it handles.

That is how `EvidenceCollector` can have three outgoing edges (batcher, reducer, failure) and still
reach exactly one: it sends a `ChunkBatchRequest`, an `AnalysisComplete` or a `RunFailureRequest`, and
each target handles only one of those types. The fan-out edge from the batcher adds a selector:

```csharp
.AddFanOutEdge<ChunkSlice>(batcher, workers, (slice, _) => slice is { } own ? [own.Slot] : [])
```

The selector returns the worker index (`Slot`) a slice goes to. Each slice carries its own slot.

Docs: [edges](https://learn.microsoft.com/en-us/agent-framework/concepts/workflows/edges).

### How a request port pauses the run

A `RequestPort` is a box with no code of ours in it. It has a request type and a response type:

```csharp
ExecutorBinding reviewPort = RequestPort.Create<BlueprintReviewRequest, BlueprintDecision>(PlanningTopology.ReviewPortId);
```

When a `BlueprintReviewRequest` reaches the port, MAF raises a `RequestInfoEvent` and the run has a
pending request. No thread waits. The facade stream
([`PlanningRunStream`](../../src/Agents/PlanForge.Agents/Workflow/PlanningRunStream.cs)) sees the
event, waits until the checkpoint holding the request is saved, then ends and hands the host a
`BlueprintAwaitingReview` update.

Later the host calls `ResumeWithBlueprintDecisionAsync`. The facade rebuilds the graph, restores the
latest checkpoint, and answers the pending request:

```csharp
pending => pending.PortInfo.PortId == PlanningTopology.ReviewPortId
    ? pending.CreateResponse(decision)
    : throw new InvalidDataException("The run is not waiting for a blueprint decision.")
```

`PlanningRunStream` then calls `run.SendResponseAsync(response)`. The port forwards the
`BlueprintDecision` along its edge to `BlueprintDecisionExecutor`. Docs:
[human-in-the-loop](https://learn.microsoft.com/en-us/agent-framework/workflows/human-in-the-loop).

### Walkthrough 1: a simple deterministic executor, `PlanningStart`

[`PlanningStart.cs`](../../src/Agents/PlanForge.Agents/Workflow/Executors/PlanningStart.cs) is the
start executor. It receives the host's `StartPlanning` request.

```csharp
int total = await source.CountChunksAsync(message.Project, cancellationToken);
```

Asks the host (through the `IRequirementsDocumentSource` port) how many chunks the run's documents
have.

```csharp
await context.QueueStateUpdateAsync(PlanningTopology.RunContextKey,
    new RunContext(message.Project, total, message.ProjectWeeks, message.Policy),
    PlanningTopology.SharedStateScope, cancellationToken);
```

Writes the run's facts into the **shared** scope `"planning"` under the key `"run"`. Every later
executor reads them with
[`RunContexts.ReadAsync`](../../src/Agents/PlanForge.Agents/Workflow/RunContexts.cs). The scope name
is required: without it the write would be private to `PlanningStart`.

```csharp
await context.AddEventAsync(new PlanningProgressEvent(PlanningStage.Analysing, AgentNames.RequirementsAnalyst, 0, total), cancellationToken);
```

Raises a progress event ("0 of total"). The facade turns it into a `StageProgressed` update.

```csharp
await context.SendMessageAsync(new ChunkBatchRequest(ChunkPosition.Start, []), targetId: null, cancellationToken);
```

Asks the batcher for the first batch: "start from the beginning, no retry chunks". The edge
`start -> batcher` carries it.

### Walkthrough 2: the chunk executors, `ChunkBatcher`, `AnalystWorker`, `EvidenceCollector`

These three form a loop. See [Chunks](#4-chunks) for the full flow. Here are the lines that use the
framework.

**[`ChunkBatcher`](../../src/Agents/PlanForge.Agents/Workflow/Executors/ChunkBatcher.cs)** receives
`ChunkBatchRequest`.

```csharp
IReadOnlyList<RequirementsChunk> chunks = message.RetryChunks.Count > 0
    ? message.RetryChunks
    : await ReadBatchAsync(message.After, context, cancellationToken);
```

A retry request carries its own chunks. A normal request carries only a position, and the batcher
reads the next chunks after it from the host.

```csharp
for (int slot = 0; slot < parallelism; slot++)
{
    int ownSlot = slot;
    IReadOnlyList<RequirementsChunk> own = [.. chunks.Where((_, index) => index % parallelism == ownSlot)];
    await context.SendMessageAsync(new ChunkSlice(slot, own), targetId: null, cancellationToken);
}
```

Deals the chunks round-robin (chunk 0 to worker 0, chunk 1 to worker 1, ...). It sends **one
`ChunkSlice` per worker, even an empty one**. The fan-in barrier needs all K workers to report, so
an idle worker must still run.

**[`AnalystWorker`](../../src/Agents/PlanForge.Agents/Workflow/Executors/AnalystWorker.cs)**
receives its `ChunkSlice`. Its ID is `PlanningTopology.WorkerId(slot)`, for example
`RequirementsAnalystWorker0`. It loops over its chunks one after the other, so at most K model calls
run at once. For each chunk:

```csharp
result = await step.AnalyseAsync(client, chunk, cancellationToken);
...
findings.Add(verifier.Verify(analysis, chunk));
```

The model proposes findings with quotes. C# (`ChunkAnalysisVerifier`) keeps only quotes that really
appear in the chunk. A failed call or an unusable answer becomes a `ChunkFailure`. The chunk is
kept so it can be sent again. At the end:

```csharp
await context.SendMessageAsync(new ChunkEvidence(message.Slot, findings, failures), targetId: null, cancellationToken);
```

**[`EvidenceCollector`](../../src/Agents/PlanForge.Agents/Workflow/Executors/EvidenceCollector.cs)**
is the target of the fan-in barrier edge. MAF delivers it the workers' `ChunkEvidence` messages.

```csharp
Absorb(message);
...
if (_state.ReceivedInRound < parallelism)
{
    return;
}
```

`Absorb` adds the worker's findings and failures to the collector's own `_state`. The check returns
early until all K workers have reported in this round. It is our own counter. It does not rely on the
barrier for correctness, and it makes the collector safe if MAF delivers the messages one at a time.

```csharp
object next = DecideNext(run);
_state.ReceivedInRound = 0;
_state.ChunksInRound = 0;
await context.SendMessageAsync(next, targetId: null, cancellationToken);
```

`DecideNext` returns one of three message types. Each type reaches a different executor:

| Situation | Message | Goes to |
|---|---|---|
| Chunks are left | `ChunkBatchRequest(After, [])` | `ChunkBatcher` |
| All chunks seen, some failed, retry pass not yet run | `ChunkBatchRequest(After, failedChunks)` | `ChunkBatcher` |
| All chunks seen, none failed (or retry pass done and none failed) | `AnalysisComplete(findings)` | `EvidenceReducerExecutor` |
| A round read no chunk while some are missing, or the retry pass still has failures | `RunFailureRequest` | `RunFailure` |

The last two lines of the class save and restore the collector's state at checkpoints. See
[Where state lives](#5-where-state-lives-framework-vs-our-code).

### Walkthrough 3: executors that pause for a human

Two pauses exist. Both use a request port in the graph and an executor on each side.

**Pause 1: [`SolutionArchitectExecutor`](../../src/Agents/PlanForge.Agents/Workflow/Executors/SolutionArchitectExecutor.cs)
then the review port.** The architect receives the `RequirementsDigest`. `TryDesignAsync` asks the
model for a blueprint and has `BlueprintVerifier` check it. A rejected answer gets one repair round
with the list of errors (`MaxRounds = 2`). On success:

```csharp
await context.QueueStateUpdateAsync(PlanningTopology.ProposedBlueprintKey, blueprint, PlanningTopology.SharedStateScope, cancellationToken);
...
await context.SendMessageAsync(new BlueprintReviewRequest(blueprint), targetId: null, cancellationToken);
```

The blueprint is stored in shared state first, because the decision step needs it after the pause.
Then the `BlueprintReviewRequest` goes to the review port. The run pauses. On failure it sends a
`RunFailureRequest` (with `Digest` set) to `RunFailure` instead.

**After the answer: [`BlueprintDecisionExecutor`](../../src/Agents/PlanForge.Agents/Workflow/Executors/BlueprintDecisionExecutor.cs).**
It receives the `BlueprintDecision` that the port forwards.

```csharp
TechBlueprint proposed = await context.ReadStateAsync<TechBlueprint>(
        PlanningTopology.ProposedBlueprintKey, PlanningTopology.SharedStateScope, cancellationToken)
    ?? throw new InvalidOperationException("The proposed blueprint is missing from the workflow state.");
```

The blueprint, and later the digest, come back from shared state. Executor fields would have been
lost if the process restarted during the pause. Then C# applies the user's swaps
(`BlueprintDecisionApplier.Apply`). On success it does two things:

```csharp
await context.YieldOutputAsync(approved, cancellationToken);
await context.SendMessageAsync(new TaskBreakdownRequest(approved, digest), targetId: null, cancellationToken);
```

The yield tells the host the blueprint is approved. The message continues the workflow to the
decomposer. If the decision does not fit, it yields a `RunFailed` and sends nothing, so the run ends.

**Pause 2: [`RunFailure`](../../src/Agents/PlanForge.Agents/Workflow/Executors/RunFailure.cs) and
the retry port.** `RunFailure` handles two message types, so it uses the non-generic `Executor`:

```csharp
.ConfigureRoutes(routes => routes
    .AddHandler<RunFailureRequest>(OfferRetryAsync)
    .AddHandler<RetryAccepted>(RetryAsync))
```

`OfferRetryAsync` keeps the failure in `_pending` and sends a `RetryOffer` to the retry port. The run
pauses. When the host accepts, the port sends a `RetryAccepted` back to `RunFailure`, and
`RetryAsync` re-sends the saved input:

```csharp
object again = failure.TaskInput is { } taskInput
    ? taskInput
    : failure.Digest is { } digest
        ? digest
        : failure.Batch ?? throw new InvalidOperationException("The failure names nothing to retry.");
```

Each of the three types has an edge to a different executor (batcher, architect, decomposer), so the
type picks the step to repeat. Only the failed step runs again.

### The other executors

| Executor | Receives | Does | Sends or yields |
|---|---|---|---|
| [`EvidenceReducerExecutor`](../../src/Agents/PlanForge.Agents/Workflow/Executors/EvidenceReducerExecutor.cs) | `AnalysisComplete` | `EvidenceReducer.Reduce` merges findings into a digest (C#). Saves it under `digest` in shared state. | Yields and sends `RequirementsDigest`. |
| [`TaskDecomposerExecutor`](../../src/Agents/PlanForge.Agents/Workflow/Executors/TaskDecomposerExecutor.cs) | `TaskBreakdownRequest` | Model proposes epics, stories, tasks. `PlanHierarchyVerifier` checks. One repair round. | `TaskBreakdown`, or `RunFailureRequest` (with `TaskInput`). |
| [`CapacityAllocatorExecutor`](../../src/Agents/PlanForge.Agents/Workflow/Executors/CapacityAllocatorExecutor.cs) | `TaskBreakdown` | Reads pool availability, `IPlanAllocator.Allocate` assigns tasks (C#, no model). | Yields `PlanProposal`. Sends nothing. |

---

## 4. Chunks

### What a chunk is

A chunk is a piece of one requirements document, small enough for one model call. It is a
`RequirementsChunk`
([file](../../src/Agents/PlanForge.Agents.Abstractions/Planning/RequirementsChunk.cs)): the text, a
`ChunkPosition` and a `SourceLocation` (document, heading path, lines, page or slide). The position is
`(DocumentOrdinal, ChunkIndex)`: which document in the run's list, and which chunk within it. Positions
sort in reading order, so "the chunk after position P" always has one meaning.

### Where chunks come from

The agents library does **not** cut documents. The host does, once, when a document is uploaded:

1. [`ProcessRequirementsDocumentHandler`](../../src/App/PlanForge.Application/Services/Documents/ProcessRequirementsDocumentHandler.cs)
   extracts the text, creates a `StructureAwareChunker`, feeds it the extracted parts with `Add(...)`
   and calls `Finish()`. A `ChunkWriter` stores each chunk in the `DocumentChunks` table. A document that
   needs more than `MaxChunksPerDocument` chunks is failed.
2. [`StructureAwareChunker`](../../src/App/PlanForge.Application/Helpers/Documents/Chunking/StructureAwareChunker.cs)
   applies these rules (from its code and class comment):
   - A section starts at each heading, and at each new page or slide.
   - Small neighbouring sections are merged until the character budget is reached.
   - A section over the budget is split by
     [`PieceSplitter`](../../src/App/PlanForge.Application/Helpers/Documents/Chunking/PieceSplitter.cs).
     Its pieces are never merged with other sections. Consecutive pieces overlap by a few characters.
   - A chunk gets the heading path of its first section and the exact range of its lines.
   - The same input always gives the same chunks.
3. The sizes are configuration, in the `Ingestion` section of
   [`appsettings.json`](../../src/App/PlanForge.Api/appsettings.json):

   | Setting | Value | Meaning |
   |---|---|---|
   | `ChunkCharacterBudget` | 48000 | Target size of a chunk, in characters. |
   | `ChunkOverlapCharacters` | 400 | Overlap between pieces of a split section. |
   | `MaxChunksPerDocument` | 500 | Limit per document. |

   [`IngestionOptions`](../../src/App/PlanForge.Infrastructure/Documents/IngestionOptions.cs) binds
   them, and
   [`DependencyInjection.cs`](../../src/App/PlanForge.Infrastructure/DependencyInjection.cs) turns them
   into `ChunkingSettings` and `IngestionPolicy`.

So chunks exist before any run starts. A planning run only **reads** them.

### How the workflow reads them

The library asks for chunks through the port
[`IRequirementsDocumentSource`](../../src/Agents/PlanForge.Agents.Abstractions/Planning/IRequirementsDocumentSource.cs):
`CountChunksAsync(project, ct)` and `ReadChunksAsync(project, after, maxCount, ct)`. The host's
[`EfRequirementsDocumentSource`](../../src/App/PlanForge.Infrastructure/Agents/EfRequirementsDocumentSource.cs)
implements it. Reads are **paged by position**: it returns up to `maxCount` chunks strictly after
`after`, walking the run's documents in the snapshot's order. That is why a checkpoint can hold just a
position and not the chunks.

The two settings that shape a round, in
[`PlanForgeAgentsOptions`](../../src/Agents/PlanForge.Agents/PlanForgeAgentsOptions.cs):

| Setting | Default | Range | Meaning |
|---|---|---|---|
| `MapParallelism` (K) | 4 | 1 to 16 | Parallel analyst workers. Stored per run in the `PlanningRun` row, because the graph's shape depends on it. |
| `MapBatchSizePerWorker` | 2 | 1 to 10 | Chunks per worker per round. |

Neither is set in `appsettings.json`, so the defaults apply. `DependencyInjection.cs` binds the
`PlanForgeAgents` section, and reads `MapParallelism` when a run is queued. One round reads
`K x batch size` chunks (8 by default):

```csharp
int batchSize = parallelism * options.Value.MapBatchSizePerWorker;
```

### How chunks flow

One round, with the default K = 4:

1. `EvidenceCollector` (or `PlanningStart` the first time) sends `ChunkBatchRequest(After, [])`.
2. `ChunkBatcher` reads up to 8 chunks after `After`.
3. **Fan-out.** It deals them round-robin and sends 4 `ChunkSlice` messages. The edge's selector sends
   slice `i` to worker `i`.
4. The 4 workers run **in parallel**, each handling its own chunks in order.
5. **Fan-in.** Each worker sends a `ChunkEvidence`. The barrier edge delivers them to
   `EvidenceCollector`.
6. **Loop back.** When all 4 have reported, the collector sends the next `ChunkBatchRequest` to the
   batcher, with `After` set to the last position any worker reported.

The loop ends when every chunk has been seen. Then the collector starts a **retry pass** if some
failed. The pass sends the failed chunks once more through the same batcher, in
`ChunkBatchRequest.RetryChunks`. After it, the collector sends `AnalysisComplete`, or a failure if
chunks still fail. The loop is bounded: a round that reads no chunk while some are missing ends in
`RunFailure`, and the retry pass runs only once (`RetryPassStarted`).

### How chunks are tracked across the run

| What | Held in | Meaning |
|---|---|---|
| `RunContext.TotalChunks` | Shared state, key `run` | Total chunks, counted once by `PlanningStart`. |
| `CollectorState.After` | Collector state | The highest position any worker reported. The next batch starts after it. |
| `CollectorState.ReceivedInRound` | Collector state | How many workers reported this round. Compared with K. |
| `CollectorState.ChunksInRound` | Collector state | Chunks the round carried. Zero means no progress. |
| `CollectorState.Findings` | Collector state | Verified findings so far, one entry per analysed chunk. |
| `CollectorState.Failures` | Collector state | Chunks that failed in the current pass, with their text. |
| `CollectorState.RetryPassStarted` | Collector state | Whether the retry pass has begun. |
| `ChunkPosition` | In every chunk and finding | The chunk's identity: `(DocumentOrdinal, ChunkIndex)`. |

Progress is `Findings.Count` against `TotalChunks`. The collector raises it as a
`PlanningProgressEvent`. The host stores it in the `PlanningRun` row through
`RunPlanningJobHandler` (`ChunksAnalysed` and `ChunkTotal`).

### Where results are combined

In
[`EvidenceReducer`](../../src/Agents/PlanForge.Agents/Analysis/EvidenceReducer.cs), called by
[`EvidenceReducerExecutor`](../../src/Agents/PlanForge.Agents/Workflow/Executors/EvidenceReducerExecutor.cs):

```csharp
RequirementsDigest digest = reducer.Reduce(message.Findings);
```

`Reduce` is plain C# with no model:

- It sorts the findings by chunk position first. The digest is the same whatever order the workers
  finished in.
- It merges capabilities with the same name (ignoring case and spaces).
- It merges technologies with the same key from the host's `ISkillNameNormaliser`. A technology named
  as `Mandated` anywhere is `Mandated`.
- It gives each distinct quote (per document) an `EvidenceId` and links it to the capabilities and
  technologies it supports.
- The result is a `RequirementsDigest` with the count of chunks analysed.

---

## 5. Where state lives: framework vs our code

"Owner" says who writes the code that keeps and saves the state. "Checkpoint" says how it is saved and
restored. Anything marked *unconfirmed* is behaviour inside MAF that this page cannot verify from our
code or the docs.

| State | Where | Owner | Lifetime | Saved and restored at checkpoints |
|---|---|---|---|---|
| Collector progress (`CollectorState`: counters, `After`, findings, failures) | Field `_state` in [`EvidenceCollector`](../../src/Agents/PlanForge.Agents/Workflow/Executors/EvidenceCollector.cs) | Our field. Saved through MAF's state API. | Per run. Survives a pause or restart. | Our hook `OnCheckpointingAsync` calls `QueueStateUpdateAsync("collector", _state)`. Our hook `OnCheckpointRestoredAsync` sets `_state = await ReadStateAsync<CollectorState>("collector") ?? new()`. MAF calls the hooks and stores the value in the checkpoint. |
| Pending failure (`RunFailureRequest`) | Field `_pending` in [`RunFailure`](../../src/Agents/PlanForge.Agents/Workflow/Executors/RunFailure.cs) | Same pattern as the collector. | Until the retry is accepted. Survives a restart. | `OnCheckpointingAsync` saves it under `"failure"` only when it is not null. `OnCheckpointRestoredAsync` reads it back. See open point 3. |
| Run context (`RunContext`), digest, proposed blueprint | Shared scope `"planning"`, keys `run`, `digest`, `proposedBlueprint` ([`PlanningTopology`](../../src/Agents/PlanForge.Agents/Workflow/PlanningTopology.cs)) | MAF holds the store. We choose keys and values. | Per run. Survives a pause or restart. | MAF captures shared state in each checkpoint. Writes are queued and committed between supersteps (builder docs). Our executors only read and write. |
| Messages between executors (`ChunkSlice`, `ChunkEvidence`, ...) | Pending messages inside the MAF run | MAF holds them. We define the records. | One superstep, then consumed. The pending ones survive in a checkpoint. | MAF saves pending messages. Our [`PlanningJsonContext`](../../src/Agents/PlanForge.Agents/Workflow/PlanningJsonContext.cs) serialises our record types. |
| Pending requests (review port, retry port) | Inside the MAF run | MAF. | Until answered. Survive a restart. | MAF saves them in the checkpoint. When a restored run starts, it announces them again as `RequestInfoEvent`. `PlanningRunStream` answers the first one the host's callback accepts. |
| Checkpoint payload (the whole snapshot) | A JSON document | MAF creates it. Our code stores it. | Replaced after every superstep. | `CheckpointManager.CreateJson(new PortCheckpointStore(...), PlanningJsonContext.CheckpointOptions)` in the facade. |
| Checkpoint store | [`PortCheckpointStore`](../../src/Agents/PlanForge.Agents/Workflow/PortCheckpointStore.cs) (library), [`EfPlanningCheckpointStore`](../../src/App/PlanForge.Infrastructure/Agents/EfPlanningCheckpointStore.cs) (host), table `WorkflowCheckpoints` | Ours: both classes. | Survives restarts. One row per run. | MAF's store interface (`ICheckpointStore<JsonElement>`) is implemented by `PortCheckpointStore`, which forwards to the host port. `SaveAsync` deletes the run's older checkpoint and inserts the new one in one transaction. The session ID is the run ID. The index it returns has at most one entry. |
| Resume handle | `ResumeStreamingAsync(workflow, latest, ct)` in the facade | MAF API, our call | Per resume | The facade fetches `FindLatestAsync` and resumes from it. The workflow must have the same shape and IDs as the one that saved it. |
| Graph shape (K, executor IDs, version) | Rebuilt by `Create` each time. `PlanningTopology.Version` is 4. | Our code | Per run | Not saved in the checkpoint by our code. K is stored in the `PlanningRun` row and passed back as `MapParallelism`. Bump `Version` when the shape changes. |
| Run status, K, chunks analysed and total, plan | `PlanningRun` and plan rows (PostgreSQL) | Host (Application, Infrastructure) | Permanent | Not part of the checkpoint. Updated from `PlanningUpdate` records the facade yields. |
| Source text of chunks | `DocumentChunks` table | Host | Permanent | Not in the checkpoint. The checkpoint holds positions. The collector's `Failures` list holds copies of failed chunks. |
| Stream bookkeeping (`paused`, `plan`, `checkpointed`) | Local variables in [`PlanningRunStream`](../../src/Agents/PlanForge.Agents/Workflow/PlanningRunStream.cs) | Our code | One call of the stream | Not saved. It holds a pause or a plan back until the checkpoint that holds it is saved (`SuperStepCompletedEvent` with a checkpoint and pending requests). |
| Progress events (`PlanningProgressEvent`) | Raised with `AddEventAsync` | Events are MAF. The record is ours. | Instant | Not state and not saved. |
| Stateless collaborators (steps, verifiers, allocator, pool source) | Constructor parameters | Ours | One run, one graph | Not state. The factory builds a new graph per run, so nothing carries over. `AnalystWorker` has no field. |

How a restart works, using the rows above. A run is mid-analysis and the process dies. The host
resumes it. The facade builds the same graph (same K, same IDs), loads the latest checkpoint through
`PortCheckpointStore`, and MAF restores shared state, pending messages and pending requests. MAF then
calls `OnCheckpointRestoredAsync` on the collector and the failure step so they rebuild their fields.
The run continues after the last finished superstep. `MapBatchSizePerWorker` documents the cost:
a restart repeats at most one batch.

What MAF does inside checkpoints, from the
[checkpoints docs](https://learn.microsoft.com/en-us/agent-framework/workflows/checkpoints): a
checkpoint is taken at the end of each superstep. It captures executor state, pending messages,
pending requests and shared state. Resume needs the same topology and executor IDs.

---

## 6. The `Create` method

`Create(parallelism, analystClient, architectClient, decomposerClient)` first checks its arguments.
Then it creates the executors, then the edges.

### Creating the executors

```csharp
List<ExecutorBinding> workers = [.. Enumerable.Range(0, parallelism).Select(slot => (ExecutorBinding)new AnalystWorker(slot, analystClient, step, verifier))];
```

K workers, one per slot. `ExecutorBinding` is MAF's wrapper type for "something the builder can
connect". The cast makes them one list that a fan-out edge can take.

```csharp
ExecutorBinding reviewPort = RequestPort.Create<BlueprintReviewRequest, BlueprintDecision>(PlanningTopology.ReviewPortId);
ExecutorBinding retryPort = RequestPort.Create<RetryOffer, RetryAccepted>(PlanningTopology.RetryPortId);
```

The two pauses. A port is an `ExecutorBinding` too, so it can sit in the graph like an executor.

The other lines create one executor each and pass in the collaborators. The three model clients are
chosen by the facade, one per agent. The others are C# only.

### Building the graph

```csharp
return new WorkflowBuilder(start)
```

`start` is the first executor. The run's input message goes to it.

| Edge | Reason |
|---|---|
| `AddEdge(start, batcher)` | Start sends the first batch request. |
| `AddFanOutEdge<ChunkSlice>(batcher, workers, selector)` | Slice `i` goes to worker `i` only. |
| `AddFanInBarrierEdge(workers, collector)` | The collector runs after the workers report. |
| `AddEdge(collector, batcher)` | Loop back: next batch or retry pass. |
| `AddEdge(collector, reduceStep)` | All analysed. |
| `AddEdge(collector, failure)` | Chunks could not be analysed. |
| `AddEdge(reduceStep, architect)` | The digest goes to the architect. |
| `AddEdge(architect, reviewPort)` | Pause 1. |
| `AddEdge(reviewPort, decision)` | The answer goes to the decision step. |
| `AddEdge(architect, failure)` | No usable blueprint. |
| `AddEdge(failure, retryPort)` and `AddEdge(retryPort, failure)` | Pause 2: offer a retry, get the answer. |
| `AddEdge(failure, batcher)`, `AddEdge(failure, architect)`, `AddEdge(failure, decomposer)` | A retry re-sends only the failed step's input. |
| `AddEdge(decision, decomposer)` | Approved blueprint to the decomposer. |
| `AddEdge(decomposer, allocatorStep)` | Verified tasks to the allocator. |
| `AddEdge(decomposer, failure)` | No usable breakdown. |

```csharp
.WithOutputFrom(reduceStep, decision, allocatorStep)
.Build();
```

Only the executors listed here may yield output the host sees: the digest, the approved blueprint (or
`RunFailed`), and the plan. `Build()` validates the graph and returns the `Workflow`.

Where an executor has several outgoing edges (`collector`, `failure`), message type chooses the
target. See [How a message finds the next executor](#how-a-message-finds-the-next-executor).

---

## 7. The collaborators

The factory gets these through its constructor. Each is a small, separate piece.

| Collaborator | Job |
|---|---|
| `IRequirementsDocumentSource` (port) | Counts and reads chunks. See [Chunks](#4-chunks). |
| `IResourcePoolSource` (port) | Gives the team's availability to the allocator. |
| `RequirementsAnalystStep`, `SolutionArchitectStep`, `TaskDecomposerStep` | Each builds a prompt, calls the model through `AgentStepRunner` with structured output, and validates the answer against a record. One repair attempt. |
| `ChunkAnalysisVerifier` | C#: keeps only quotes that really appear in the chunk. |
| `EvidenceReducer` | C#: merges findings into a digest. |
| `BlueprintVerifier`, `BlueprintDecisionApplier` | C#: check the blueprint and apply the user's swaps. |
| `PlanHierarchyVerifier` | C#: checks epics, stories, tasks and the dependency graph, and assigns IDs. |
| `IPlanAllocator` (`PlanAllocator`) | C#: assigns tasks within capacity. |
| `PoolSkillIndexFactory` | Builds a skill index of the pool, read again at each use so counts are current. |
| `IOptions<PlanForgeAgentsOptions>` | Batch size per worker. |

The pause and checkpoint plumbing around the workflow:

- [`PlanningWorkflowFacade`](../../src/Agents/PlanForge.Agents/Workflow/PlanningWorkflowFacade.cs):
  the public `IPlanningWorkflow`. It starts or resumes runs.
- [`PortCheckpointStore`](../../src/Agents/PlanForge.Agents/Workflow/PortCheckpointStore.cs): MAF's
  store interface over the host's `IPlanningCheckpointStore`.
- [`PlanningRunStream`](../../src/Agents/PlanForge.Agents/Workflow/PlanningRunStream.cs): reads
  workflow events and yields updates. Holds a pause or the plan back until its checkpoint is saved.
- [`PlanningEventMapper`](../../src/Agents/PlanForge.Agents/Workflow/PlanningEventMapper.cs): maps MAF
  events and requests to the public `PlanningUpdate` records.

---

## 8. A run, step by step

The host queues a job. The job calls `IPlanningWorkflow.StartAsync(StartPlanning)`.

**Before the graph.** The facade checks that model clients exist for the Analyst, Architect and
Decomposer. If one is missing the run ends with `RunFailed(LlmNotConfigured)`. Otherwise it calls
`Create(...)` and starts the workflow with checkpointing on.

1. **PlanningStart.** Counts chunks (say 20), saves the run context, reports "0 of 20".
2. **ChunkBatcher.** With K = 4 and 2 per worker, reads 8 chunks and deals 2 to each worker.
3. **AnalystWorker x 4, in parallel.** Each reads its chunks. The model proposes capabilities and
   technologies with quotes. C# keeps the quotes that exist in the chunk.
4. **EvidenceCollector.** Waits for all 4, updates progress, asks for the next 8. Steps 2 to 4
   repeat until all 20 are seen. MAF checkpoints after each superstep. Failed chunks get one retry
   pass.
5. **EvidenceReducer.** C# merges all findings into one digest. It is yielded to the host and stored
   in shared state.
6. **SolutionArchitect.** The model proposes a blueprint. C# verifies it (one repair round) and sets
   origin tags, pool counts and gaps.
7. **Pause 1: BlueprintReview.** The host shows the blueprint to the user. The run is saved. Nothing
   is in memory.
8. **The user decides.** The host calls `ResumeWithBlueprintDecisionAsync`. The facade rebuilds the same
   graph, restores the latest checkpoint and answers the pending request.
9. **BlueprintDecisionApplier.** C# applies the swaps against the **current** pool. The approved
   blueprint is yielded. A decision that does not fit ends the run with `RunFailed(BlueprintInvalid)`.
10. **TaskDecomposer.** The model proposes epics, stories and tasks. C# verifies and assigns IDs.
11. **CapacityAllocator.** C# assigns tasks within capacity. Tasks nobody can cover are reported as
    unassigned with a reason.
12. **End.** The allocator yields `PlanProposal`. The facade yields it as `PlanProposed`, held back
    until its checkpoint is saved. The host stores it as plan version 1.

**Failure path** (steps 4, 6 and 10). The step sends a `RunFailureRequest` to `RunFailure`, which keeps
it and sends a `RetryOffer` to the retry port. The run pauses (pause 2). The host sees `RunFailed`.
On retry the host calls `RetryFailedRunAsync`. The facade rebuilds the graph, restores the checkpoint
and answers with `RetryAccepted`. `RunFailure` re-sends the saved input to the failed step only.

**Unexpected errors.** A step that throws gets no retry offer. The facade ends the stream with
`RunFailed(Unexpected)`. After a process restart the host calls `ResumeAfterInterruptionAsync`, which
resumes from the latest checkpoint.

---

## 9. Open points

Confirmed from the official MAF docs
([builder and execution](https://learn.microsoft.com/en-us/agent-framework/concepts/workflows/builder-and-execution),
[edges](https://learn.microsoft.com/en-us/agent-framework/concepts/workflows/edges),
[executors](https://learn.microsoft.com/en-us/agent-framework/concepts/workflows/executors),
[state](https://learn.microsoft.com/en-us/agent-framework/concepts/workflows/state),
[checkpoints](https://learn.microsoft.com/en-us/agent-framework/workflows/checkpoints),
[human-in-the-loop](https://learn.microsoft.com/en-us/agent-framework/workflows/human-in-the-loop)):

- The engine works in supersteps. Messages sent in one superstep are delivered in the next. Routing
  is "based on type and conditions". Executors in a superstep run concurrently, and the engine waits
  for all of them before the next one.
- Queued state updates are committed between supersteps. Checkpoints are saved at superstep
  boundaries.
- A request port pauses the run with a `RequestInfoEvent`, and a response resumes it.
- A fan-in barrier edge joins several sources into one target.

Still not confirmed:

1. **The exact rule for type-based routing.** The docs say routing is by type and conditions. The
   claim that each target of `collector` and `failure` receives only the types it handles comes from
   reading the handlers, not from MAF source.
2. **When the fan-in barrier fires.** The docs do not say whether the target gets one batch of K
   messages or K separate calls. `EvidenceCollector` counts for itself (`ReceivedInRound` against K),
   so it works either way.
3. **Stale failure state.** `RunFailure.OnCheckpointingAsync` writes `_pending` only when it is not
   null. After a retry `_pending` is null and nothing clears the earlier saved value. Whether MAF
   keeps that old value in the next checkpoint is not confirmed. A later restore could then bring a
   spent failure back.
4. **The selector's second parameter.** In `(slice, _) => ...` the second argument is unused. Its
   meaning (probably the number of targets) is not confirmed here.
5. **MAF's internal checkpoint format.** How pending messages, requests and executor state are laid out
   inside the payload is not shown by our code.
6. **Topology check on resume.** `TopologyVersion` is exposed by the facade. Where the host compares it
   with the saved run was not traced for this page.
7. **Unexpected failures.** No retry is offered. What the host does next is in the application layer.
