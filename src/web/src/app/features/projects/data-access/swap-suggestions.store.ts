import { Injectable, computed, inject, signal } from '@angular/core';
import { Subject, firstValueFrom, takeUntil } from 'rxjs';
import {
  type SwapChatTurn,
  type SwapSuggestion,
  type SwapSuggestionsResponse,
} from '../models/planning.model';
import { BlueprintReviewStore } from './blueprint-review.store';
import { classifySwapChatError } from './swap-suggestion-errors';
import { PlanningApiService } from './planning-api.service';

/** One line of the suggestion conversation. An empty `text` means "You asked for alternatives." */
export type SwapChatEntry =
  | { readonly id: number; readonly kind: 'user'; readonly text: string }
  | {
      readonly id: number;
      readonly kind: 'reply';
      readonly suggestions: readonly SwapSuggestion[];
    }
  | {
      readonly id: number;
      readonly kind: 'error';
      readonly message: string;
      readonly retryable: boolean;
    };

/** What the dialog shows of the conversation; the counts come from the API. */
export interface SwapChatView {
  readonly entries: readonly SwapChatEntry[];
  readonly asking: boolean;
  /** Messages left after the newest answer; null before the first answer. */
  readonly remainingTurns: number | null;
  readonly limitReached: boolean;
  /** The API's sentence when the message itself is refused; shown under the field. */
  readonly messageError: string | null;
}

/**
 * The suggestion conversation of the swap dialog that is open. The history sent with each message
 * is the answered turns only; the API checks the limits and cleans what the model proposes. The
 * conversation is dropped when the dialog closes. Provided by the Blueprint tab page.
 */
@Injectable()
export class SwapSuggestionsStore {
  private readonly api = inject(PlanningApiService);
  private readonly blueprint = inject(BlueprintReviewStore);
  private readonly log = signal<readonly SwapChatEntry[]>([]);
  private readonly askingState = signal(false);
  private readonly remaining = signal<number | null>(null);
  private readonly limit = signal(false);
  private readonly fieldFailure = signal<string | null>(null);
  private turns: readonly SwapChatTurn[] = [];
  private projectId = '';
  private layer = '';
  private retryMessage: string | null = null;
  private nextId = 1;
  /** Counts the conversations; an answer from an earlier one is ignored. */
  private generation = 0;
  /** Emits when the conversation is dropped, which cancels the request on its way. */
  private readonly dropped = new Subject<void>();

  readonly chat = computed<SwapChatView>(() => ({
    entries: this.log(),
    asking: this.askingState(),
    remainingTurns: this.remaining(),
    limitReached: this.limit() || this.remaining() === 0,
    messageError: this.fieldFailure(),
  }));

  /** Starts an empty conversation about one layer of the blueprint under review. */
  start(projectId: string, layer: string): void {
    this.reset();
    this.projectId = projectId;
    this.layer = layer;
  }

  /** Drops the conversation and cancels the request on its way. */
  reset(): void {
    this.generation++;
    this.dropped.next();
    this.log.set([]);
    this.askingState.set(false);
    this.remaining.set(null);
    this.limit.set(false);
    this.fieldFailure.set(null);
    this.turns = [];
    this.retryMessage = null;
  }

  /** Asks for suggestions; the message may be empty. */
  async ask(message: string): Promise<void> {
    if (this.askingState() || this.chat().limitReached) {
      return;
    }
    const text = message.trim();
    this.fieldFailure.set(null);
    this.removeErrors();
    const userId = this.append({ kind: 'user', text });
    await this.send(text, userId);
  }

  /** Sends the message that failed once more. */
  async retry(): Promise<void> {
    const text = this.retryMessage;
    if (text === null || this.askingState()) {
      return;
    }
    this.removeErrors();
    await this.send(text, null);
  }

  private async send(text: string, userId: number | null): Promise<void> {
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
          .suggestSwaps(this.projectId, runId, {
            layer: this.layer,
            message: text,
            earlierTurns: this.turns,
          })
          .pipe(takeUntil(this.dropped)),
      );
      if (generation === this.generation) {
        this.accept(text, response);
      }
    } catch (error: unknown) {
      if (generation === this.generation) {
        this.reject(error, userId);
      }
    } finally {
      if (generation === this.generation) {
        this.askingState.set(false);
      }
    }
  }

  private accept(text: string, response: SwapSuggestionsResponse): void {
    this.retryMessage = null;
    this.turns = [
      ...this.turns,
      {
        message: text,
        suggestions: response.suggestions.map(({ technology, skillName, reason }) => ({
          technology,
          skillName,
          reason,
        })),
      },
    ];
    this.remaining.set(response.remainingTurns);
    this.append({ kind: 'reply', suggestions: response.suggestions });
  }

  private reject(error: unknown, userId: number | null): void {
    const failure = classifySwapChatError(error);
    if (failure.kind === 'entry') {
      this.append({ kind: 'error', message: failure.message, retryable: failure.retryable });
      return;
    }
    this.retryMessage = null;
    this.dropUserEntry(userId);
    if (failure.kind === 'field') {
      this.fieldFailure.set(failure.message);
    } else {
      this.limit.set(true);
    }
  }

  private append(
    entry:
      | { readonly kind: 'user'; readonly text: string }
      | { readonly kind: 'reply'; readonly suggestions: readonly SwapSuggestion[] }
      | { readonly kind: 'error'; readonly message: string; readonly retryable: boolean },
  ): number {
    const id = this.nextId++;
    this.log.update((entries) => [...entries, { id, ...entry }]);
    return id;
  }

  private dropUserEntry(id: number | null): void {
    if (id !== null) {
      this.log.update((entries) => entries.filter((entry) => entry.id !== id));
    }
  }

  private removeErrors(): void {
    this.log.update((entries) => entries.filter((entry) => entry.kind !== 'error'));
  }
}
