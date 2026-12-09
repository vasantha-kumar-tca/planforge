import { DestroyRef, Injectable, computed, effect, inject, signal, untracked } from '@angular/core';
import { Subject, firstValueFrom, takeUntil } from 'rxjs';
import {
  type BlueprintDiscussionResponse,
  type BlueprintDiscussionTurn,
  type ProposedBlueprintChange,
} from '../models/planning.model';
import { BlueprintReviewStore } from './blueprint-review.store';
import {
  classifyBlueprintChatError,
  type BlueprintChatErrorAction,
} from './blueprint-discussion-errors';
import { PlanningApiService } from './planning-api.service';
import { blueprintChatTooLongMessage } from './blueprint-discussion-messages';

/** A proposed change and whether the draft already holds it as a swap. */
export interface BlueprintChatChange {
  readonly change: ProposedBlueprintChange;
  readonly accepted: boolean;
}

/** One line of the discussion. */
export type BlueprintChatEntry =
  | { readonly id: number; readonly kind: 'user'; readonly text: string }
  | {
      readonly id: number;
      readonly kind: 'reply';
      readonly answer: string;
      readonly changes: readonly BlueprintChatChange[];
      readonly mandatedLayersLeftOut: readonly string[];
    }
  | {
      readonly id: number;
      readonly kind: 'error';
      readonly message: string;
      readonly action: BlueprintChatErrorAction;
    };

/** What the dialog shows of the conversation; the counts come from the API. */
export interface BlueprintChatView {
  readonly entries: readonly BlueprintChatEntry[];
  readonly asking: boolean;
  /** Messages left: the configured turns before the first answer, then the API's figure. */
  readonly remainingTurns: number;
  /** True once the API has answered: `remainingTurns` is then its figure, not the configured one. */
  readonly turnsFromServer: boolean;
  readonly limitReached: boolean;
  /** The longest message the next turn accepts: the blueprint's figure, then the API's per answer. */
  readonly maxMessageCharacters: number;
  /** The API's sentence when the message itself is refused; shown under the field. */
  readonly messageError: string | null;
}

type StoredEntry =
  | { readonly id: number; readonly kind: 'user'; readonly text: string }
  | {
      readonly id: number;
      readonly kind: 'reply';
      readonly answer: string;
      readonly changes: readonly ProposedBlueprintChange[];
      readonly mandatedLayersLeftOut: readonly string[];
    }
  | {
      readonly id: number;
      readonly kind: 'error';
      readonly message: string;
      readonly action: BlueprintChatErrorAction;
    };

type NewEntry =
  | { readonly kind: 'user'; readonly text: string }
  | {
      readonly kind: 'reply';
      readonly answer: string;
      readonly changes: readonly ProposedBlueprintChange[];
      readonly mandatedLayersLeftOut: readonly string[];
    }
  | { readonly kind: 'error'; readonly message: string; readonly action: BlueprintChatErrorAction };

/**
 * The discussion about the blueprint under review. It is kept while the user stays on the Blueprint
 * tab of this run, so closing and reopening the dialog keeps it; another blueprint (load, refresh)
 * or `reset()` drops it. The history sent with each message is the answered turns only, together with
 * the draft swaps; the API checks the limits and cleans what the model proposes. Provided by the page.
 */
@Injectable()
export class BlueprintDiscussionStore {
  private readonly api = inject(PlanningApiService);
  private readonly blueprint = inject(BlueprintReviewStore);
  private readonly log = signal<readonly StoredEntry[]>([]);
  private readonly askingState = signal(false);
  /** The newest answer's figures; null until the first answer, then the blueprint's limits apply. */
  private readonly remaining = signal<number | null>(null);
  private readonly limit = signal(false);
  private readonly maxCharacters = signal<number | null>(null);
  private readonly fieldFailure = signal<string | null>(null);
  private readonly openState = signal(false);
  private turns: readonly BlueprintDiscussionTurn[] = [];
  private projectId = '';
  private retryMessage: string | null = null;
  private userEntryId: number | null = null;
  private nextId = 1;
  /** Counts the conversations; an answer from an earlier one is ignored. */
  private generation = 0;
  /** Emits when the conversation is dropped or cancelled, which cancels the request on its way. */
  private readonly dropped = new Subject<void>();

  private readonly limits = computed(() => this.blueprint.blueprint()?.discussionLimits ?? null);

  /** False when the blueprint carries no limits: Give feedback is unavailable and there is no chat. */
  readonly available = computed(() => this.limits() !== null);

  /** The dialog is open; the conversation is kept when it closes. */
  readonly isOpen = computed(() => this.openState() && this.available());

  /** The conversation, or null when the blueprint has no discussion limits. */
  readonly chat = computed<BlueprintChatView | null>(() => {
    const limits = this.limits();
    if (limits === null) {
      return null;
    }
    const remainingTurns = this.remaining() ?? limits.maxTurns;
    const swaps = this.blueprint.swaps();
    const entries = this.log().map((entry): BlueprintChatEntry => {
      if (entry.kind !== 'reply') {
        return entry;
      }
      return {
        ...entry,
        changes: entry.changes.map((change) => ({
          change,
          accepted: swaps.some(
            (swap) =>
              swap.layer === change.layer &&
              swap.technology === change.technology &&
              swap.skillName === change.skillName,
          ),
        })),
      };
    });
    return {
      entries,
      asking: this.askingState(),
      remainingTurns,
      turnsFromServer: this.remaining() !== null,
      limitReached: this.limit() || remainingTurns === 0,
      maxMessageCharacters: this.maxCharacters() ?? limits.maxMessageCharacters,
      messageError: this.fieldFailure(),
    };
  });

  constructor() {
    inject(DestroyRef).onDestroy(() => {
      this.reset();
    });
    // Another blueprint (load, refresh) starts the discussion again; one without limits closes the dialog.
    effect(() => {
      this.blueprint.blueprint();
      untracked(() => {
        this.reset();
        if (!this.available()) {
          this.openState.set(false);
        }
      });
    });
  }

  /** Opens the dialog for a project's blueprint; the conversation so far is kept. */
  open(projectId: string): void {
    if (!this.available()) {
      return;
    }
    this.projectId = projectId;
    this.openState.set(true);
  }

  /** Closes the dialog; a question on its way is cancelled and the conversation is kept. */
  close(): void {
    this.cancel();
    this.openState.set(false);
  }

  /** Accepting a change adds an ordinary pending swap, which Approve decides like any other. */
  accept(change: ProposedBlueprintChange): void {
    const { layer, technology, skillName } = change;
    this.blueprint.swapChoice({ layer, technology, skillName, mandatedSwapConfirmed: false });
  }

  /** Undo removes the pending swap of the layer. */
  undo(layer: string): void {
    this.blueprint.undoSwap(layer);
  }

  /** Drops the conversation and cancels the request on its way. */
  reset(): void {
    this.generation++;
    this.dropped.next();
    this.log.set([]);
    this.askingState.set(false);
    this.remaining.set(null);
    this.limit.set(false);
    this.maxCharacters.set(null);
    this.fieldFailure.set(null);
    this.turns = [];
    this.retryMessage = null;
    this.userEntryId = null;
  }

  /** Cancels the question on its way and removes its message (Escape while asking). */
  cancel(): void {
    if (!this.askingState()) {
      return;
    }
    const unanswered = this.userEntryId;
    this.generation++;
    this.dropped.next();
    this.askingState.set(false);
    this.retryMessage = null;
    this.userEntryId = null;
    this.log.update((entries) =>
      entries.filter((entry) => entry.id !== unanswered && entry.kind !== 'error'),
    );
  }

  /** Asks a question about the blueprint. */
  async ask(message: string): Promise<void> {
    const text = message.trim();
    const chat = this.chat();
    if (chat === null || text === '' || this.askingState() || chat.limitReached) {
      return;
    }
    if (text.length > chat.maxMessageCharacters) {
      this.fieldFailure.set(blueprintChatTooLongMessage(chat.maxMessageCharacters));
      return;
    }
    this.fieldFailure.set(null);
    this.removeErrors();
    this.userEntryId = this.append({ kind: 'user', text });
    await this.send(text);
  }

  /** Sends the message that failed once more. */
  async retry(): Promise<void> {
    const text = this.retryMessage;
    if (text === null || this.askingState()) {
      return;
    }
    this.removeErrors();
    await this.send(text);
  }

  private async send(text: string): Promise<void> {
    const runId = this.blueprint.blueprint()?.runId;
    if (runId === undefined) {
      return;
    }
    const generation = this.generation;
    this.retryMessage = text;
    this.askingState.set(true);
    try {
      const response = await firstValueFrom(
        this.api
          .discussBlueprint(this.projectId, runId, {
            message: text,
            pendingSwaps: this.blueprint.swaps().map(({ layer, technology, skillName }) => ({
              layer,
              technology,
              skillName,
            })),
            earlierTurns: this.turns,
          })
          .pipe(takeUntil(this.dropped)),
      );
      if (generation === this.generation) {
        this.recordAnswer(text, response);
      }
    } catch (error: unknown) {
      if (generation === this.generation) {
        this.reject(error);
      }
    } finally {
      if (generation === this.generation) {
        this.askingState.set(false);
      }
    }
  }

  private recordAnswer(text: string, response: BlueprintDiscussionResponse): void {
    this.retryMessage = null;
    this.userEntryId = null;
    this.turns = [
      ...this.turns,
      {
        message: text,
        answer: response.answer,
        proposedChanges: response.proposedChanges.map(
          ({ layer, technology, skillName, reason }) => ({ layer, technology, skillName, reason }),
        ),
      },
    ];
    this.remaining.set(response.remainingTurns);
    this.maxCharacters.set(response.maxMessageCharacters);
    this.append({
      kind: 'reply',
      answer: response.answer,
      changes: response.proposedChanges,
      mandatedLayersLeftOut: response.mandatedLayersLeftOut,
    });
  }

  private reject(error: unknown): void {
    const failure = classifyBlueprintChatError(error);
    if (failure.kind === 'entry') {
      this.append({ kind: 'error', message: failure.message, action: failure.action });
      return;
    }
    this.retryMessage = null;
    const unanswered = this.userEntryId;
    this.userEntryId = null;
    this.log.update((entries) => entries.filter((entry) => entry.id !== unanswered));
    if (failure.kind === 'field') {
      this.fieldFailure.set(failure.message);
    } else {
      this.limit.set(true);
    }
  }

  private append(entry: NewEntry): number {
    const id = this.nextId++;
    this.log.update((entries) => [...entries, { id, ...entry }]);
    return id;
  }

  private removeErrors(): void {
    this.log.update((entries) => entries.filter((entry) => entry.kind !== 'error'));
  }
}
