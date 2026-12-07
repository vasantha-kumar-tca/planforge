import { Injectable, computed, inject, signal } from '@angular/core';
import { firstValueFrom, type Subscription } from 'rxjs';
import {
  type CommentaryUnavailableReason,
  type CommentaryViewState,
  type PlanCommentary,
} from '../models/plan.model';
import { applyAgentText, type AgentDraft } from './agent-text';
import { CommentaryEventsService } from './commentary-events.service';
import {
  toRejectedViews,
  toSuggestionViews,
  type RejectedView,
  type SuggestionView,
} from './commentary-view';
import { DocumentAnnouncer } from './document-announcer.store';
import { PlanApiService } from './plan-api.service';
import { commentaryUnavailableReasonOf, isCommentaryVersionGone } from './plan-errors';
import { COMMENTARY_UNAVAILABLE_ANNOUNCEMENT, commentaryReadyAnnouncement } from './plan-messages';
import { PlanStore } from './plan.store';

/** The request for the commentary of one version: the answer, or why there is none. */
interface CommentaryRequest {
  readonly versionId: string;
  readonly status: 'loading' | 'ready' | 'unavailable';
  readonly commentary: PlanCommentary | null;
  readonly reason: CommentaryUnavailableReason | null;
}

/**
 * The explanations and suggestions of the plan version on screen. The API's matcher writes them
 * and C# checks them; this store only asks for them (once per version), holds the answer and words
 * it for the screen. Provided with the plan store.
 */
@Injectable()
export class PlanCommentaryStore {
  private readonly api = inject(PlanApiService);
  private readonly events = inject(CommentaryEventsService);
  private readonly plan = inject(PlanStore);
  private readonly announcer = inject(DocumentAnnouncer);
  private readonly request = signal<CommentaryRequest | null>(null);
  /** The "not applied" list is open for this version only: a new version collapses it. */
  private readonly rejectedOpenForVersionId = signal<string | null>(null);
  /** The projects whose suggestions list the user closed: open is the default, and a choice lasts for the session. */
  private readonly projectIdsWithSuggestionsClosed = signal<readonly string[]>([]);
  /** The explanations the matcher has written so far; a draft, replaced by the verified answer. */
  private readonly draft = signal<AgentDraft | null>(null);
  /** Counts the requests; only the latest answer is used. */
  private latestRead = 0;

  /** The whole-plan commentary of the version on screen: the answer to the request, else the stored one. */
  readonly commentary = computed<PlanCommentary | null>(() => {
    const plan = this.plan.plan();
    const request = this.request();
    if (plan === null) {
      return null;
    }
    if (request?.versionId === plan.versionId && request.commentary !== null) {
      return request.commentary;
    }
    return plan.commentary.status === 'Ready' ? plan.commentary : null;
  });
  readonly viewState = computed<CommentaryViewState>(() => {
    const plan = this.plan.plan();
    if (plan === null) {
      return 'idle';
    }
    if (this.commentary() !== null) {
      return 'ready';
    }
    const request = this.request();
    return request?.versionId === plan.versionId && request.status !== 'ready'
      ? request.status
      : 'idle';
  });
  /** The draft explanation lines while the request runs; none once it has settled. */
  readonly draftLines = computed<readonly string[]>(() =>
    this.viewState() === 'loading' ? (this.draft()?.lines ?? []) : [],
  );
  /** Why there are no explanations: not set up (no retry) or failed (retry), else null. */
  readonly unavailableReason = computed<CommentaryUnavailableReason | null>(() =>
    this.viewState() === 'unavailable' ? (this.request()?.reason ?? 'Failed') : null,
  );
  /** The suggestions with their lines worded, for the whole plan. */
  readonly suggestionViews = computed<SuggestionView[]>(() =>
    toSuggestionViews(this.commentary(), {
      tasks: this.plan.tasksById(),
      members: this.plan.plan()?.members ?? [],
    }),
  );
  /** The suggestions the checker refused, with the reason in words. */
  readonly rejectedViews = computed<RejectedView[]>(() =>
    toRejectedViews(this.commentary(), this.plan.tasksById()),
  );
  readonly rejectedExpanded = computed(() => {
    const versionId = this.plan.plan()?.versionId ?? null;
    return versionId !== null && this.rejectedOpenForVersionId() === versionId;
  });

  /**
   * Asks for the commentary of the version on screen, unless it came with it, was already asked for,
   * or is not the current version: no model request is sent for an older version.
   */
  async requestForVersionOnScreen(projectId: string): Promise<void> {
    const plan = this.plan.plan();
    if (
      plan === null ||
      !plan.isCurrent ||
      plan.commentary.status === 'Ready' ||
      this.request()?.versionId === plan.versionId
    ) {
      return;
    }
    await this.fetch(projectId, plan.versionId);
  }

  /** Asks again after a failure. */
  async retry(projectId: string): Promise<void> {
    const plan = this.plan.plan();
    if (plan !== null) {
      await this.fetch(projectId, plan.versionId);
    }
  }

  /** Whether the suggestions list of the project is open. Read it inside a `computed` to follow changes. */
  isSuggestionsExpanded(projectId: string): boolean {
    return !this.projectIdsWithSuggestionsClosed().includes(projectId);
  }

  setSuggestionsExpanded(projectId: string, open: boolean): void {
    this.projectIdsWithSuggestionsClosed.update((closed) => {
      const others = closed.filter((id) => id !== projectId);
      return open ? others : [...others, projectId];
    });
  }

  setRejectedExpanded(open: boolean): void {
    this.rejectedOpenForVersionId.set(open ? (this.plan.plan()?.versionId ?? null) : null);
  }

  /** The run left Plan ready: forget the request and any answer still on its way. */
  reset(): void {
    this.latestRead++;
    this.request.set(null);
    this.draft.set(null);
    this.rejectedOpenForVersionId.set(null);
  }

  private async fetch(projectId: string, versionId: string): Promise<void> {
    const read = ++this.latestRead;
    this.request.set({ versionId, status: 'loading', commentary: null, reason: null });
    this.draft.set(null);
    const drafting = this.followDraft(projectId, versionId, read);
    try {
      const commentary = await firstValueFrom(this.api.requestCommentary(projectId, versionId));
      this.endDraft(drafting, read);
      if (read === this.latestRead && commentary.versionId === this.plan.plan()?.versionId) {
        this.request.set({ versionId, status: 'ready', commentary, reason: null });
        this.announcer.announce(commentaryReadyAnnouncement(commentary.suggestions.length));
      }
    } catch (error: unknown) {
      this.endDraft(drafting, read);
      if (read === this.latestRead) {
        await this.failed(projectId, versionId, error);
      }
    }
  }

  /** Opens the draft stream just before the request is sent. */
  private followDraft(projectId: string, versionId: string, read: number): Subscription {
    return this.events.watch(projectId, versionId).subscribe((text) => {
      if (read === this.latestRead) {
        this.draft.update((current) => applyAgentText(current, text));
      }
    });
  }

  /** The request settled: close the draft stream and drop the draft, whatever the outcome. */
  private endDraft(drafting: Subscription, read: number): void {
    drafting.unsubscribe();
    if (read === this.latestRead) {
      this.draft.set(null);
    }
  }

  /** A 404 means the version moved on: read the latest plan, whose version is asked for in turn. */
  private async failed(projectId: string, versionId: string, error: unknown): Promise<void> {
    if (isCommentaryVersionGone(error)) {
      this.request.set(null);
      await this.plan.loadLatest(projectId);
      return;
    }
    const reason = commentaryUnavailableReasonOf(error);
    this.request.set({ versionId, status: 'unavailable', commentary: null, reason });
    this.announcer.announce(COMMENTARY_UNAVAILABLE_ANNOUNCEMENT, 'notice');
  }
}
