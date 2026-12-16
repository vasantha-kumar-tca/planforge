# Plan: Pre-Day-4 spikes (backlog item 4a)

Branch `chore/day4-spikes`. No production code, no UI, no new package (the spike pins the
already evaluated [MAF 1.28.0](../dependencies/agent-framework-workflows.md), `OpenAI` 2.15.0,
`Microsoft.Extensions.AI*` 10.11.1). Facts go into §8 of this plan.

## 1. Goal

Answer the open questions before Day 4 is designed, so its design rests on observed behaviour.
AC1: pass/fail per endpoint and model for structured output and tool calling, plus the error
types seen. AC2: default models per agent. AC3: a paused workflow saved as JSON resumes in a new
process, or the failure is recorded with a fallback design. AC4: the blueprint Follow-ups rows
(provider spike, MAF API spike, LiteLLM `/v1`) are marked done with links to §8.

## 2. Questions, pass criteria and method

Rules for every run: only the synthetic inputs below, never client data; keys are read only
through configuration (the Api's user secrets via its `UserSecretsId`, or environment variables
the user sets), never printed; no HTTP or Debug logging; a failure is recorded as exception type,
HTTP status, inner exception type and the provider's error `code`, never the raw message
(some 401 messages echo part of the key).

Synthetic inputs: a one-page fictional requirements text ("Contoso room booking", eight numbered
requirements, one mandated technology); for A5 a 48,000-character text built by repeating
numbered fictional requirements (`Ingestion:ChunkCharacterBudget` is 48,000).

**A. Provider spike** (ADR 0010), for each endpoint (DeepSeek, Gemini, LiteLLM on
`http://127.0.0.1:4000/v1` with a virtual key) and each candidate model. The run was narrowed
to LiteLLM by the user's choice (§8 A):

| # | Question | Pass when |
|---|---|---|
| A1 | Structured output with `json_schema`; else `json_object` with schema in the prompt | Response deserialises into the output record and passes validation in 3 of 3 calls; mode recorded as `JsonSchema`, `JsonObject` or `None` |
| A2 | MAF tool calling: a `ChatClientAgent` with one `AIFunction` (`get_member_hours(memberId)`, fixed answer) | The function is called with the right argument and the answer contains its result, 3 of 3 |
| A3 | Tools and structured output in one run (what the Solution Architect needs) | As A1 and A2 together |
| A4 | Error types reaching `FallbackChatClient`: wrong key, unknown model, unreachable port, a 1 s `AttemptTimeout`, unsupported `json_schema` (if any) | Each surfaces as a type `LlmFailureClassifier` already classifies as ADR 0010 expects (401 no fallback, 4xx no fallback, connection/timeout fall back). A mismatch is a finding, not a pass |
| A5 | Chunk cap: one 48,000-character chunk on each analyst candidate | Valid A1 output within the 120 s `AttemptTimeout`; record input/output tokens and latency, and the estimate for 500 chunks at the default parallelism |
| A6 | OpenAI .NET SDK against LiteLLM `/v1` with a virtual key | A1 passes through LiteLLM; no key and a wrong key both give 401 |

A1 to A3 run twice: on raw clients built as ADR 0010 builds them, and through the app chain
(`AddPlanForgeLlm` and the keyed per-agent `IChatClient`), so `StructuredOutputChatClient` and
`FallbackChatClient` are exercised as they will be on Day 4. Through LiteLLM each candidate is a
model profile (today `Fast` → `planner-fast`, `Reasoning` → `planner-reasoning`); the measured
`StructuredOutput` and `ToolCalling` values replace the provisional ones in `Llm:Models` of
`appsettings.json`, not an example file (ADR 0030).

**B. MAF API spike** (ADR 0014), with the pinned version and no LLM (executors are plain C#):

| # | Question | Pass when |
|---|---|---|
| B1 | Fan-in edge method | Two workers fan out and a barrier receives both results; exact method name recorded |
| B2 | JSON checkpoint store type | A custom store (files on disk, standing in for `PortCheckpointStore`) plugs into the JSON checkpoint manager; type and interface recorded |
| B3 | `ResumeStreamingAsync` signature | Exact signature recorded and used in B4 |
| B4 | A pending `RequestPort` request survives a JSON checkpoint and resume in a new process | Process 1 runs fan-out, fan-in, reaches a `RequestPort<ReviewRequest, ReviewDecision>`, checkpoints and exits. Process 2 restores from the files, sees the same request (id and payload), answers it; the next executor runs once, earlier executors do not run again, the output holds state from before the pause |
| B5 | Internal message records in checkpoints | An `internal` record crosses the checkpoint; what MAF needs (`JsonSerializerContext`, type registration) recorded |
| B6 | Topology mismatch | Resuming with a changed graph fails; the exception type is recorded (Day 4 maps it to "start a new run") |

## 3. Contracts

None changed. §8 A changes the `StructuredOutput` and `ToolCalling` values in `Llm:Models` and the agent
routes in `Llm:Agents` of [appsettings.json](../../src/App/PlanForge.Api/appsettings.json)
([ADR 0030](../adr/0030-named-model-profiles-and-checked-in-llm-settings.md)).

## 4. Who executes, and the spike code

**ai-agent-engineer** runs A and B (it owns the LLM provider setup and MAF). The spike is one
console app **outside the repository**, in the agent's scratchpad directory. It is never added to
the solution and is deleted once findings are reported; review checks that `git status` shows no
spike files.

Recommendation: **delete it; do not keep an opt-in test category.** A live test without keys can
only skip or fail, and a parked folder is an unreferenced file (`no-shortcuts.md`); no test calls a
real LLM (`agent-framework.md`), and a live-run project needs an ADR (Day 9). Day 4 turns B4 to B6
into normal tests in `PlanForge.Agents.Tests`; A is re-run from §8 A.

## 5. Where findings go

- Facts, measurements and pass/fail: §8 of this plan (a plan, so it can be edited).
- Default models and capability values: §8 and `Llm:Models` in `appsettings.json` (§3).
- A result that changes an accepted decision: a **new ADR** that supersedes the old one in part.
  ADR 0010, 0014 and 0029 are not edited.
- Blueprint Follow-ups: three rows marked done, linking to §8.

## 6. What would change the Day 4 design

- **B4 fails** (request not re-emitted or not answerable after restore): checkpoint 1 becomes
  application state, like checkpoint 2. The workflow is split in two: stage 1 ends by yielding
  the verified blueprint; approval starts stage 2 with the approved blueprint as input.
  `RunFailure`'s `RequestPort` retry offer is replaced by resuming the failed stage from its
  latest checkpoint. New ADR superseding ADR 0014 in part; `IPlanningWorkflow`'s
  `ResumeWithBlueprintDecisionAsync` keeps its shape.
- **B2: no pluggable JSON store**: `PortCheckpointStore` implements MAF's storage interface
  directly; port unchanged.
- **B5: MAF needs public message types**: an ADR on the library's public surface.
- **A3 fails on every endpoint**: tool-using agents make two calls (tool phase in free text, then
  a structured call without tools). New ADR; affects Solution Architect, Task Decomposer and
  Resource Matcher.
- **A1 or A2 fails on one endpoint**: configuration only (`StructuredOutput`, `ToolCalling`).
- **A4 mismatch**: a separate `fix/` item for `LlmFailureClassifier` with tests, before Day 4.
- **A5 fails**: lower `ChunkCharacterBudget` in `appsettings.json` (configuration, recorded in §8).

## 7. Work breakdown

1. [ai-agent-engineer · configure-llm-provider] Run A1 to A6 and report raw results in the §8
   shape. Needs LiteLLM running (`docker compose --profile app up -d --wait litellm`).
2. [ai-agent-engineer · add-workflow-checkpoint] Run B1 to B6 (parallel with 1). Delete the
   spike folder; report `git status`.
3. [solution-architect · design-feature-plan] Write §8; choose default models by the rule
   below; write an ADR only if §6 applies.
4. [ai-agent-engineer · configure-llm-provider] Record the chosen models and capabilities in
   `Llm:Models` (and routes in `Llm:Default` / `Llm:Agents`) of
   [appsettings.json](../../src/App/PlanForge.Api/appsettings.json); the user-secrets example
   file no longer exists (ADR 0030).
5. [docs-sync · update-adr-index] Mark the three blueprint rows done with links to §8; index any
   new ADR.

Model rule: `RequirementsAnalyst`, `SkillAliasSuggester`, `WhatIfParser`: the cheapest model
passing A1 and A5. `SolutionArchitect`, `TaskDecomposer`, `ResourceMatcher`, `GapRiskReviewer`:
the strongest model passing A3. Each gets a fallback on another endpoint that passes the same
(with only LiteLLM in scope, the fallback is the other profile on the same endpoint; §8 A).

Tests: none added (no production code). Checks: each spike question has a recorded result;
`dotnet build` and `dotnet test` unchanged; no spike file in `git status`.

## 8. Findings

### A. Provider spike: LiteLLM passes with `JsonObject`

Run 2026-12-01 by ai-agent-engineer after the [model-profiles refactor](llm-model-profiles.md).
Scope (user's choice): LiteLLM only, `http://127.0.0.1:4000/v1`; profiles `Fast` (`planner-fast`,
DeepSeek) and `Reasoning` (`planner-reasoning`). A1 to A3 ran on a raw client and the app chain
with matching results. No §6 change applies (A3 passes with `JsonObject`; the A4 mismatch is
fixed), so no new ADR.

| # | Fast | Reasoning |
|---|---|---|
| A1 | Pass 3/3, `json_schema` and `json_object`; 1.1-1.9 s; 318/260 tokens | Pass 3/3, both modes; 1.4-1.8 s; 357/228 |
| A2 | Pass 3/3; 0.9-2.4 s | Pass 3/3 with `ToolCalling` set to `true`; 1.4-1.6 s |
| A3 | `json_schema` **fails** (raw 3/5, chain 2/5: four `JsonException`, one 400 `invalid_request_error`); `json_object` 5/5 | `json_schema` **flaky** (raw 3/3, chain 2/3 then 4/5: reply not JSON); `json_object` 3/3, 3/3, 5/5; 1.9-2.3 s; 1455/290 |
| A5 | Pass, 47,935 chars: 1.6-1.9 s, ~10.96k/190 tokens; 500 chunks at K=4 ~210-240 s | Pass (`JsonObject`): 3.5 s, ~12.8k/0.5k; 500 chunks ~436 s |
| A6 | Pass: wrong key and no key give 401 | Pass |

A4 (classification through LiteLLM): wrong key, 401 → Unauthorized, no fallback (correct).
Unknown model, LiteLLM 403 `key_model_access_denied` → Unauthorized, no fallback (acceptable
under ADR 0010). Tool request with no `ToolCalling` profile in the chain → `LlmChainException`
(correct). **Mismatch:** with SDK retries = 2, unreachable port and timeout arrived as
`AggregateException` → Unexpected, no fallback. Fixed in `4dd81b1`; a rerun through LiteLLM
confirmed the fallback.

**Chosen models** (§7 rule; step 4 writes them to `appsettings.json`):

- Both profiles: `StructuredOutput: JsonObject` (`json_schema` is unreliable with tools, A3) and
  `ToolCalling: true` (changes `Reasoning` from `false`).
- `RequirementsAnalyst`, `SkillAliasSuggester`, `WhatIfParser`: default chain `Fast` →
  `Reasoning` (`Fast` is the cheapest passing A1 and A5).
- `SolutionArchitect`, `TaskDecomposer`, `ResourceMatcher`, `GapRiskReviewer`: `Reasoning` →
  `Fast` (the strongest passing A3).
- **Deviation:** the fallback is on the same endpoint, because only LiteLLM was in scope. A
  LiteLLM outage stops both profiles; a second endpoint needs its own A run first.

**Re-run** (when a model or profile changes): start LiteLLM (§7 step 1); create a throwaway
console app in the agent's scratchpad, outside the repository (§4), pinning the versions above;
read the key only from the Api's user secrets, following the §2 rules; run A1 to A3 raw and
through `AddPlanForgeLlm`, then A4 to A6; update this subsection and `Llm:Models`; delete the app
and confirm `git status` is clean.

### B. MAF API spike: all six pass

Run on 2026-12-01 by ai-agent-engineer with `Microsoft.Agents.AI.Workflows` 1.28.0, in a
throwaway console app outside the repository (deleted afterwards). No §6 fallback applies, so
ADR 0014 stands and no new ADR is needed.

| # | Result | What Day 4 uses |
|---|---|---|
| B1 | Pass | `WorkflowBuilder.AddFanInBarrierEdge(IEnumerable<ExecutorBinding> sources, ExecutorBinding target)`. The barrier executor receives **each message separately**, not a list. |
| B2 | Pass | Implement `ICheckpointStore<JsonElement>`: `CreateCheckpointAsync(string sessionId, JsonElement value, CheckpointInfo? parent)`, `RetrieveCheckpointAsync(string sessionId, CheckpointInfo)`, `RetrieveIndexAsync(string sessionId, CheckpointInfo? withParent)`. Plug in with `CheckpointManager.CreateJson(ICheckpointStore<JsonElement>, JsonSerializerOptions)`. The abstract class `JsonCheckpointStore` has the same members. |
| B3 | Pass | Start: `InProcessExecution.RunStreamingAsync<T>(workflow, input, CheckpointManager, string? sessionId, ct)`. Resume: `InProcessExecution.ResumeStreamingAsync(Workflow, CheckpointInfo, CheckpointManager, CancellationToken)` returns `ValueTask<StreamingRun>`. Latest checkpoint: `manager.GetLatestCheckpointAsync(sessionId)`. |
| B4 | Pass | Across two processes the request id and payload were identical after restore. After the answer, the next executor ran once and read the barrier's state; start, workers and barrier did not run again. Details below. |
| B5 | Pass | `internal` records need no registration: plain `JsonSerializerOptions` or a source-generated context both work (a context missing a type also worked). Reflection-based serialization must stay **enabled**: without it MAF's own `FanInEdgeState` fails to serialize. |
| B6 | Pass | Resuming with a changed graph throws `System.IO.InvalidDataException` ("The specified checkpoint is not compatible with the workflow") from `ResumeStreamingAsync`, before streaming starts. Day 4 maps it to "start a new run". |

**B4 in detail** (how Day 4 drives the `RequestPort`):

1. MAF emits `RequestInfoEvent` when the request is raised. The pending request is part of the
   checkpoint, and on resume MAF re-emits the same `RequestInfoEvent` before it replays.
2. Read events with `run.WatchStreamAsync(true, ct)` and break on the request event.
   `WatchStreamAsync(false)` ended the stream early, before the request arrived.
3. Answer with `request.CreateResponse(...)` passed to `run.SendResponseAsync(...)`.

**Gotchas Day 4 must design for** (each becomes a test in `PlanForge.Agents.Tests`):

- A barrier handler typed `List<T>` or `T[]` is **silently never called** (B1). The barrier
  handles one `T` at a time and collects results in its own state until all sources reported.
- An executor that sends or yields a custom type must declare it by overriding
  `ConfigureProtocol` with `SendsMessage<T>()` / `YieldsOutput<T>()`; otherwise MAF throws
  "cannot send messages of type ...".
- `QueueStateUpdateAsync` / `ReadStateAsync` are scoped per executor by default. State shared
  between executors (for example the barrier's collected results read by the next executor)
  must use the same `scopeName` on both sides.
- Do not turn off reflection-based JSON serialization in the agents library or its hosts (B5).

**Effect on the Day 4 design:** `PortCheckpointStore` implements `ICheckpointStore<JsonElement>`
(or derives from `JsonCheckpointStore`) and delegates to the existing port; the port does not
change. Checkpoint 1 stays a MAF `RequestPort` as ADR 0014 decides. Message records stay
`internal`.
