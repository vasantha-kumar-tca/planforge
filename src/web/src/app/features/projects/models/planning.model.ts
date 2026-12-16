import { type OriginTag } from '../../../shared/ui/origin-tag/origin-tag';

// Mirrors the API's planning DTOs (plan day4-architect-checkpoint, section 3.2).

export type { OriginTag };

export type PlanningRunStatus =
  | 'Running'
  | 'AwaitingBlueprintReview'
  | 'BlueprintApproved'
  | 'PlanReady'
  | 'Failed'
  | 'Completed'
  | 'NeedsClarification';

/**
 * `ApplyingDecision` is the stage after the user approved the blueprint; then the run breaks the
 * work into tasks (`DecomposingTasks`), assigns them (`AllocatingCapacity`) and reviews gaps and
 * risks (`ReviewingRisks`).
 */
export type PlanningStage =
  | 'CheckingScope'
  | 'Analysing'
  | 'DesigningBlueprint'
  | 'ApplyingDecision'
  | 'DecomposingTasks'
  | 'AllocatingCapacity'
  | 'ReviewingRisks';

/** Why planning stopped before it began. Matches the backend `ClarificationReason`. */
export type ClarificationReason = 'NotBuildable' | 'DifferentProducts' | 'ConflictingDocuments';

/**
 * Why a run ended without planning: the documents do not describe something to build, describe
 * different products, or contradict each other. The summary and the questions are written by the
 * server, naming the files, and shown as plain text.
 */
export interface PlanningClarification {
  readonly reason: ClarificationReason;
  readonly summary: string;
  readonly questions: readonly string[];
}

/** Why a run failed: a stable code and the message to show as is. */
export interface PlanningFailure {
  readonly code: string;
  readonly message: string;
}

/** A documentation page a tool returned in the same agent step that cited it. */
export interface ExternalReference {
  readonly sourceName: string;
  readonly sourceDisplayName: string;
  readonly title: string;
  readonly url: string;
}

/** What one agent did with one external source in its step; counted by the server, never read from model text. */
export interface ExternalSourceUsage {
  readonly sourceName: string;
  readonly sourceDisplayName: string;
  readonly calls: number;
  readonly refused: number;
  readonly failed: number;
  readonly unavailable: boolean;
}

/** What one agent did with external tools in its step. */
export interface ExternalToolUsage {
  readonly agentName: string;
  readonly agentDisplayName: string;
  readonly sources: readonly ExternalSourceUsage[];
}

export type ExternalCallStatus = 'Running' | 'Done' | 'Refused' | 'Failed' | 'TimedOut';

export type ExternalCallRefusal =
  'UrlNotAllowed' | 'BudgetUsedUp' | 'ArgumentTooLong' | 'HiddenCharacter' | 'UnsupportedArgument';

export type ExternalToolKind = 'Search' | 'Fetch' | 'Other';

/**
 * `ExternalCallResponse`: one call an agent makes to an external tool, shown live and never stored.
 * A call reports Running and then Done, Failed or TimedOut, or only Refused; the line with the same
 * agent and call number is replaced. `target` is a short cleaned search phrase or page path.
 */
export interface ExternalCall {
  readonly runId: string;
  readonly stage: string;
  readonly agentName: string;
  readonly agentDisplayName: string;
  readonly sourceName: string;
  readonly sourceDisplayName: string;
  readonly toolName: string;
  readonly toolKind: ExternalToolKind;
  readonly callNumber: number;
  readonly status: ExternalCallStatus;
  readonly refusal: ExternalCallRefusal | null;
  readonly target: string | null;
}

/** A limitation of a finished step; `message` is the sentence to show. */
export interface PlanningWarning {
  readonly stage: string;
  readonly code: string;
  readonly message: string;
}

/** How a run picks the people it plans for (`PlanningScopeResponse.Mode`). */
export type PlanningScopeMode = 'EntirePool' | 'Teams' | 'BestTechnology';

/**
 * `PlanningScopeResponse`: the scope a run was started with. `teamIds` and `teamNames` are in the same order and empty
 * unless the mode is Teams; the names are as at run time, so match teams by ID.
 */
export interface PlanningScope {
  readonly mode: PlanningScopeMode;
  readonly teamIds: readonly string[];
  readonly teamNames: readonly string[];
}

/** `StartPlanningRunRequest`: `teamIds` is empty unless the mode is Teams. */
export interface StartPlanningRunRequest {
  readonly mode: PlanningScopeMode;
  readonly teamIds: readonly string[];
}

/** A team the scope dialog can offer; the projects feature owns its copy of the shape. */
export interface TeamOption {
  readonly id: string;
  readonly name: string;
  readonly memberCount: number;
}

export interface PlanningRun {
  readonly runId: string;
  readonly projectId: string;
  readonly status: PlanningRunStatus;
  readonly stage: PlanningStage;
  readonly chunksAnalysed: number;
  readonly chunkTotal: number;
  readonly failure: PlanningFailure | null;
  readonly canRetry: boolean;
  readonly warnings: readonly PlanningWarning[];
  /** Set only when the status is NeedsClarification. */
  readonly clarification: PlanningClarification | null;
  readonly createdAt: string;
  readonly updatedAt: string;
  readonly scope: PlanningScope;
}

/**
 * `AgentTextResponse`: one line of an agent's draft text, as written so far. A line is replaced by
 * its index, never appended to. `stage` is empty for the commentary stream.
 */
export interface AgentText {
  readonly stage: string;
  readonly agentName: string;
  readonly attempt: number;
  readonly line: number;
  readonly text: string;
}

/** The body of the 202 answers to start, decision and retry. */
export interface PlanningRunAccepted {
  readonly runId: string;
}

/** A quote from a requirements document that supports a choice. */
export interface ChoiceEvidence {
  readonly evidenceId: string;
  readonly quote: string;
  readonly documentName: string;
  readonly location: string;
}

/** The choice a user swap replaced. */
export interface ReplacedChoice {
  readonly technology: string;
  readonly origin: OriginTag;
  readonly mandatedSwapConfirmed: boolean;
}

export interface TechChoice {
  readonly layer: string;
  readonly technology: string;
  readonly skillName: string;
  readonly origin: OriginTag;
  readonly poolHolderCount: number;
  readonly potentialGap: boolean;
  readonly rationale: string;
  readonly evidence: readonly ChoiceEvidence[];
  readonly replaces: ReplacedChoice | null;
  readonly references: readonly ExternalReference[];
}

/** `BlueprintDiscussionLimitsResponse`: the configured limits of the blueprint discussion. */
export interface BlueprintDiscussionLimits {
  readonly maxTurns: number;
  readonly maxMessageCharacters: number;
}

/** `BlueprintResponse`: the choices come in the API's order and are shown in it. */
export interface TechBlueprint {
  readonly runId: string;
  readonly status: 'AwaitingBlueprintReview' | 'BlueprintApproved';
  readonly approvedAt: string | null;
  readonly choices: readonly TechChoice[];
  /** What the Solution Architect did with external tools; null when nothing was recorded. */
  readonly externalTools: ExternalToolUsage | null;
  readonly citedPages: readonly ExternalReference[];
  /** Null or missing when the run is not waiting for the review: the discussion cannot be used. */
  readonly discussionLimits?: BlueprintDiscussionLimits | null;
}

export interface ChoiceSwap {
  readonly layer: string;
  readonly technology: string;
  readonly skillName: string;
  readonly mandatedSwapConfirmed: boolean;
}

/** Approval only: the swaps the user made, at most one per layer. */
export interface BlueprintDecisionRequest {
  readonly swaps: readonly ChoiceSwap[];
}

/** `SwapAlternativeRequest`: one suggestion as it is sent back with the earlier turns. */
export interface SwapAlternative {
  readonly technology: string;
  readonly skillName: string;
  readonly reason: string;
}

/** `SwapSuggestionResponse`: an alternative with the number of people in the pool who hold its skill. */
export interface SwapSuggestion extends SwapAlternative {
  readonly poolHolderCount: number;
}

/** `SwapChatTurnRequest`: a message that was answered, and what it was answered with. */
export interface SwapChatTurn {
  readonly message: string;
  readonly suggestions: readonly SwapAlternative[];
}

/** `SwapSuggestionsRequest`: the layer, the new message (it may be empty) and the earlier turns. */
export interface SwapSuggestionsRequest {
  readonly layer: string;
  readonly message: string;
  readonly earlierTurns: readonly SwapChatTurn[];
}

/** `SwapSuggestionsResponse`: 0 to 3 suggestions, and the limits that still apply. */
export interface SwapSuggestionsResponse {
  readonly suggestions: readonly SwapSuggestion[];
  readonly remainingTurns: number;
  readonly maxMessageCharacters: number;
}

/** `PendingSwapRequest`: a swap the user has made and not yet approved, sent so the advisor sees the draft. */
export interface PendingSwapInput {
  readonly layer: string;
  readonly technology: string;
  readonly skillName: string;
}

/** `BlueprintChangeRequest`: a change the assistant proposed, sent back with the earlier turns. */
export interface BlueprintChangeIdea {
  readonly layer: string;
  readonly technology: string;
  readonly skillName: string;
  readonly reason: string;
}

/** `ProposedBlueprintChangeResponse`: a checked change; the holder count, tag and gap are the API's. */
export interface ProposedBlueprintChange extends BlueprintChangeIdea {
  readonly currentTechnology: string;
  readonly poolHolderCount: number;
  readonly originIfAccepted: OriginTag;
  readonly potentialGap: boolean;
}

/** `BlueprintTurnRequest`: a question that was answered, the answer and the changes proposed with it. */
export interface BlueprintDiscussionTurn {
  readonly message: string;
  readonly answer: string;
  readonly proposedChanges: readonly BlueprintChangeIdea[];
}

/** `BlueprintDiscussionRequest`: the new message, the draft swaps and the earlier turns. */
export interface BlueprintDiscussionRequest {
  readonly message: string;
  readonly pendingSwaps: readonly PendingSwapInput[];
  readonly earlierTurns: readonly BlueprintDiscussionTurn[];
}

/** `BlueprintDiscussionResponse`: the answer, 0 to 3 changes, the Mandated layers left out and the limits. */
export interface BlueprintDiscussionResponse {
  readonly answer: string;
  readonly proposedChanges: readonly ProposedBlueprintChange[];
  readonly mandatedLayersLeftOut: readonly string[];
  readonly remainingTurns: number;
  readonly maxMessageCharacters: number;
}
