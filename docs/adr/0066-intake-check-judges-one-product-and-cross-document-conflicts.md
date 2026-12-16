# 0066. Intake check also judges one product and conflicts between documents

- **Status**: Accepted
- **Date**: 2026-12-16
- **Extends**: [ADR 0053](0053-intake-scope-check-as-first-workflow-stage.md) (intake scope check
  as the first workflow stage)

## Context

A run plans over all ready documents of a project together. The intake check of ADR 0053 only
asks "do these documents describe something to build". A user put a hiring-platform PDF
(TalentFlowAI) and an Event Planning PRD into one project. Both are buildable, so the check
passed and planning merged two unrelated products into one blueprint and one task list.

Two more judgements are needed before analysis: do all documents describe **one** product, and
do documents **contradict each other** (budget, deadline, mandated technology, scope)? The user
decided that a single document contradicting itself does not stop a run, that the run ends with
the existing `NeedsClarification` status, and that there is no in-app choice: the user deletes or
moves a document and starts a new run.

Both judgements are about meaning, so an LLM must propose them. Golden rule 3 still holds: C#
validates the proposal and decides. To name the documents involved, C# must know which text came
from which document. Today `IntakeSampleReader` returns unlabelled strings.

## Decision

1. **The same Intake Checker call returns two more findings.** `IntakeVerdict` gains `Products`
   (a short name and the document numbers for each product the model sees) and `Conflicts` (a
   fixed topic `Budget | Deadline | MandatedTechnology | Scope`, a short description and the
   document numbers). No second agent and no second call.
2. **The sample is labelled by document number.** The reader groups excerpts per document and
   numbers documents 1..N in run order (`ChunkPosition.DocumentOrdinal + 1`). The model sees
   only numbers and excerpts, never file names. C# maps numbers to file names from
   `RequirementsChunk.Location.DocumentName`, which the existing port already fills. No port,
   `ProjectRef` or app type changes, so the library stays host-independent (golden rule 4).
3. **C# validates and decides.** A pure validator keeps only document numbers that are in the
   sample, gives each document to at most one product, drops empty products, and keeps a
   conflict only when it names at least two different sampled documents. A sample with one
   document ignores both findings. Order of decision: not buildable, then different products
   (two or more products left), then conflicting documents (one or more conflicts left), else
   proceed.
4. **C# writes the texts the user sees** for the two new outcomes: a fixed-template summary that
   names the documents by file name, and fixed or templated questions, all within the existing
   limits (summary 400, question 300 characters, 2 to 5 questions). The model's free text is
   used only as bounded fragments (product name, conflict description).
5. **The clarification carries a reason** (`ClarificationReason`: `NotBuildable`,
   `DifferentProducts`, `ConflictingDocuments`) from the library through the domain, the response
   and the UI, so the panel shows the right next step. Old rows read as `NotBuildable`.
6. **Fail open stays.** An unusable verdict raises `IntakeCheckInconclusive` and planning goes
   on, as in ADR 0053.
7. **`PlanningTopology.Version` stays 5.** No executor, edge or message type changes; the verdict
   lives inside one step and is never checkpointed.

## Alternatives considered

- **A separate consistency agent after the scope check**: clearer single job, but a second call
  per run, a new executor and a topology bump. The judgements read the same sample, so one call
  is enough. Rejected.
- **Send file names to the model and let it name them**: simpler prompt, but file names are user
  text (an injection surface) and the model could misspell or invent them. Rejected; numbers
  are checkable.
- **Add file names to `ProjectRef`**: works, but duplicates data the chunk port already carries
  and changes a public record for no gain. Rejected.
- **Deterministic checks (keyword overlap, regex on budgets)**: cannot tell complementary
  documents from unrelated ones, nor "React" vs "Angular" as a conflict. Rejected.

## Consequences

- Positive: mixed or conflicting projects stop before any blueprint is invented, and the user
  sees which files to fix. The reason lets the UI give the right next step.
- Negative: a larger structured answer, so a small model fails the schema more often; that ends
  in the inconclusive warning, not a block. A document that convinces the model "these are one
  product" passes the check (same accepted risk as ADR 0053). A wrong "different products"
  stops a valid run; the user's way out is to start again after merging or rewording.
- Enforcement: unit tests for the validator and the text composer (limits always hold); workflow
  tests with a fake `IChatClient` per acceptance criterion, including hostile text and bad
  document numbers; a prompt test that file names never reach the model; the topology test
  still pins 5; domain and persistence tests for the reason.
