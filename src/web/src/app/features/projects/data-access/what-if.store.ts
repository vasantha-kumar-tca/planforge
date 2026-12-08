import { Injectable, computed, inject, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { type WhatIfPreview } from '../models/what-if.model';
import { DocumentAnnouncer } from './document-announcer.store';
import { PlanStore } from './plan.store';
import { PlanVersionsStore } from './plan-versions.store';
import { classifyWhatIfError, type WhatIfError } from './what-if-errors';
import { WhatIfApiService } from './what-if-api.service';
import {
  WHAT_IF_FIELD_ERROR,
  WHAT_IF_MAX_LENGTH,
  whatIfAppliedAnnouncement,
} from './what-if-messages';

/** What a preview card is now: still open for a decision, or why it no longer is. */
export type WhatIfCardState = 'open' | 'discarded' | 'replaced' | 'applied' | 'stale';

/** One line of the chat log. */
export type WhatIfEntry =
  | { readonly id: number; readonly kind: 'user'; readonly text: string }
  | {
      readonly id: number;
      readonly kind: 'preview';
      readonly preview: WhatIfPreview;
      readonly state: WhatIfCardState;
      /** The version this card made, when `state` is `applied`. */
      readonly appliedNumber: number | null;
    }
  | {
      readonly id: number;
      readonly kind: 'applied';
      readonly versionId: string;
      readonly number: number;
      readonly previousVersionId: string;
      readonly previousNumber: number;
    }
  | { readonly id: number; readonly kind: 'error'; readonly error: WhatIfError };

/** What the chat is doing: waiting for the user, reading a message, or saving a version. */
export type WhatIfBusy = 'idle' | 'sending' | 'applying';

/** What to repeat when the user presses "Try again". */
type Retry =
  | { readonly type: 'parse'; readonly message: string }
  | { readonly type: 'choose'; readonly changeIndex: number; readonly memberId: string }
  | { readonly type: 'apply' };

/**
 * The What-If chat of the open project: the log, the preview being decided on and the three calls.
 * The API reads, checks and applies every change; this store only keeps the conversation (in memory
 * until the project page is left) and hands the saved version to the plan store. Provided with the plan store.
 */
@Injectable()
export class WhatIfStore {
  private readonly api = inject(WhatIfApiService);
  private readonly plan = inject(PlanStore);
  private readonly versions = inject(PlanVersionsStore);
  private readonly announcer = inject(DocumentAnnouncer);
  private readonly log = signal<readonly WhatIfEntry[]>([]);
  private readonly busyState = signal<WhatIfBusy>('idle');
  private readonly fieldFailure = signal<string | null>(null);
  private projectId = '';
  private nextId = 1;
  private retryTarget: Retry | null = null;

  readonly entries = this.log.asReadonly();
  readonly busy = this.busyState.asReadonly();
  /** The sentence under the input when the message itself is not valid. */
  readonly fieldError = this.fieldFailure.asReadonly();
  /** The newest preview card while it can still be decided on, else null. */
  readonly openPreview = computed(() => {
    const entries = this.log();
    const index = lastPreviewIndex(entries);
    const last = index < 0 ? null : entries[index];
    return last?.kind === 'preview' && last.state === 'open' ? last.preview : null;
  });

  /** Opens the chat of this project; another project's conversation is dropped. */
  enter(projectId: string): void {
    if (projectId !== this.projectId) {
      this.projectId = projectId;
      this.log.set([]);
      this.busyState.set('idle');
      this.fieldFailure.set(null);
      this.retryTarget = null;
    }
  }

  /** Reads one message. A message that is empty or longer than 500 characters is refused before any call. */
  async send(message: string): Promise<void> {
    const text = message.trim();
    if (this.busyState() !== 'idle') {
      return;
    }
    if (text === '' || text.length > WHAT_IF_MAX_LENGTH) {
      this.fieldFailure.set(WHAT_IF_FIELD_ERROR);
      return;
    }
    this.fieldFailure.set(null);
    this.append({ id: this.newId(), kind: 'user', text });
    await this.parse(text);
  }

  /** The user chose one person of a question: the same preview is checked again with that person. */
  async choose(changeIndex: number, memberId: string): Promise<void> {
    const preview = this.openPreview();
    const plan = this.plan.plan();
    if (preview === null || plan === null || this.busyState() !== 'idle') {
      return;
    }
    this.retryTarget = { type: 'choose', changeIndex, memberId };
    this.busyState.set('sending');
    try {
      const changes = preview.changes.map((change) =>
        change.index === changeIndex ? { ...change.request, memberId } : change.request,
      );
      const checked = await firstValueFrom(
        this.api.check(this.projectId, preview.basedOnVersionId, changes),
      );
      this.updateOpenPreview(checked);
    } catch (error: unknown) {
      this.fail(error, plan.number);
    } finally {
      this.busyState.set('idle');
    }
  }

  /** Saves the open preview as the next version and shows it on the plan. */
  async apply(): Promise<boolean> {
    const preview = this.openPreview();
    const plan = this.plan.plan();
    if (preview === null || plan === null || !preview.canApply || this.busyState() !== 'idle') {
      return false;
    }
    this.retryTarget = { type: 'apply' };
    this.busyState.set('applying');
    const sentFilter = this.plan.filter();
    try {
      const saved = await firstValueFrom(
        this.api.apply(
          this.projectId,
          preview.basedOnVersionId,
          preview.changes.map((change) => change.request),
          sentFilter,
        ),
      );
      this.markOpenPreview('applied', saved.number);
      this.append({
        id: this.newId(),
        kind: 'applied',
        versionId: saved.versionId,
        number: saved.number,
        previousVersionId: preview.basedOnVersionId,
        previousNumber: preview.basedOnVersionNumber,
      });
      this.plan.showRestored(saved, sentFilter);
      void this.versions.loadList(this.projectId);
      this.announcer.announce(whatIfAppliedAnnouncement(saved.number), 'success');
      return true;
    } catch (error: unknown) {
      this.fail(error, plan.number);
      return false;
    } finally {
      this.busyState.set('idle');
    }
  }

  /** The user dropped the preview: nothing is saved and no version is made. */
  discard(): void {
    this.markOpenPreview('discarded', null);
  }

  /** Repeats what failed last: the message, the choice or the apply. */
  async retry(): Promise<void> {
    const target = this.retryTarget;
    if (target === null || this.busyState() !== 'idle') {
      return;
    }
    this.removeErrors();
    switch (target.type) {
      case 'parse':
        await this.parse(target.message);
        break;
      case 'choose':
        await this.choose(target.changeIndex, target.memberId);
        break;
      case 'apply':
        await this.apply();
        break;
    }
  }

  /** The plan was read again after "Reload plan": the error is answered. */
  dismissErrors(): void {
    this.removeErrors();
  }

  private async parse(message: string): Promise<void> {
    const plan = this.plan.plan();
    if (plan === null) {
      return;
    }
    this.retryTarget = { type: 'parse', message };
    this.busyState.set('sending');
    try {
      const preview = await firstValueFrom(this.api.parse(this.projectId, plan.versionId, message));
      this.markOpenPreview('replaced', null);
      this.append({
        id: this.newId(),
        kind: 'preview',
        preview,
        state: 'open',
        appliedNumber: null,
      });
    } catch (error: unknown) {
      this.fail(error, plan.number);
    } finally {
      this.busyState.set('idle');
    }
  }

  private fail(error: unknown, shownNumber: number): void {
    const failure = classifyWhatIfError(error, shownNumber);
    if (failure.field && this.retryTarget?.type === 'parse') {
      this.fieldFailure.set(failure.message);
      return;
    }
    if (failure.stale) {
      this.markOpenPreview('stale', null);
    }
    this.append({ id: this.newId(), kind: 'error', error: failure });
  }

  private append(entry: WhatIfEntry): void {
    this.log.update((entries) => [...entries, entry]);
  }

  private newId(): number {
    return this.nextId++;
  }

  private updateOpenPreview(preview: WhatIfPreview): void {
    this.replaceLastPreview((entry) => ({ ...entry, preview }));
  }

  private markOpenPreview(state: WhatIfCardState, appliedNumber: number | null): void {
    this.replaceLastPreview((entry) =>
      entry.state === 'open' ? { ...entry, state, appliedNumber } : entry,
    );
  }

  private replaceLastPreview(
    change: (entry: Extract<WhatIfEntry, { kind: 'preview' }>) => WhatIfEntry,
  ): void {
    this.log.update((entries) => {
      const index = lastPreviewIndex(entries);
      const found = index < 0 ? null : entries[index];
      if (found?.kind !== 'preview') {
        return entries;
      }
      return entries.map((entry, position) => (position === index ? change(found) : entry));
    });
  }

  private removeErrors(): void {
    this.log.update((entries) => entries.filter((entry) => entry.kind !== 'error'));
  }
}

/** The position of the newest preview card, or -1. */
function lastPreviewIndex(entries: readonly WhatIfEntry[]): number {
  for (let index = entries.length - 1; index >= 0; index--) {
    if (entries[index]?.kind === 'preview') {
      return index;
    }
  }
  return -1;
}
