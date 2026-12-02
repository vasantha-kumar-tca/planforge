import { HttpErrorResponse } from '@angular/common/http';
import { Injectable, computed, inject, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { problemFromError } from '../../../core/http/problem-details';
import { type ChoiceSwap, type TechBlueprint, type TechChoice } from '../models/planning.model';
import { DocumentAnnouncer } from './document-announcer.store';
import { classifyApproveError, type PlanningActionError } from './planning-errors';
import { PlanningApiService } from './planning-api.service';
import {
  PLANNING_LOAD_FAILED_MESSAGE,
  REFRESH_FAILED_MESSAGE,
  swapSavedAnnouncement,
  swapsPendingAnnouncement,
  swapUndoneAnnouncement,
  reviewedAnnouncement,
} from './planning-messages';
import { PlanningRunStore } from './planning-run.store';
import { type LoadStatus } from './projects-outcomes';

interface BlueprintReviewState {
  readonly loadStatus: LoadStatus;
  readonly loadError: string | null;
  readonly blueprint: TechBlueprint | null;
  readonly swaps: readonly ChoiceSwap[];
  /** Layers the user marked as read; kept in the browser only, never sent to the API. */
  readonly reviewedLayers: readonly string[];
  readonly approving: boolean;
  readonly approveError: string | null;
  readonly needsRefresh: boolean;
}

const INITIAL_STATE: BlueprintReviewState = {
  loadStatus: 'idle',
  loadError: null,
  blueprint: null,
  swaps: [],
  reviewedLayers: [],
  approving: false,
  approveError: null,
  needsRefresh: false,
};

/**
 * The blueprint of the latest run and the user's draft of swaps. The draft stays in the browser
 * until Approve sends it in one decision; this store decides nothing about origin, holder counts
 * or gaps, the API does. Provided by the page.
 */
@Injectable()
export class BlueprintReviewStore {
  private readonly api = inject(PlanningApiService);
  private readonly planning = inject(PlanningRunStore);
  private readonly announcer = inject(DocumentAnnouncer);
  private readonly state = signal<BlueprintReviewState>(INITIAL_STATE);
  private projectId = '';
  private runId = '';

  readonly loadStatus = computed(() => this.state().loadStatus);
  /** Why the blueprint could not be read: the API's message for a 409, else a generic one. */
  readonly loadError = computed(() => this.state().loadError);
  readonly blueprint = computed(() => this.state().blueprint);
  /** The swaps the user made so far, at most one per layer. */
  readonly swaps = computed(() => this.state().swaps);
  readonly swapCount = computed(() => this.state().swaps.length);
  /** Layers marked as reviewed in this visit (a mark is a reading aid, not a decision). */
  readonly reviewedLayers = computed(() => this.state().reviewedLayers);
  readonly reviewedCount = computed(() => this.state().reviewedLayers.length);
  /** What is still open at Approve: gaps not swapped away, rows not reviewed, swaps pending. */
  readonly openItems = computed<OpenItems>(() => {
    const { blueprint, swaps, reviewedLayers } = this.state();
    const choices = blueprint?.choices ?? [];
    const swapped = new Set(swaps.map((swap) => swap.layer));
    const reviewed = new Set(reviewedLayers);
    return {
      gaps: choices.filter((choice) => choice.potentialGap && !swapped.has(choice.layer)),
      unreviewed: choices.filter((choice) => !reviewed.has(choice.layer)),
      swaps: swaps.map((swap) => ({
        layer: swap.layer,
        from: choices.find((choice) => choice.layer === swap.layer)?.technology ?? swap.layer,
        to: swap.technology,
      })),
    };
  });
  /** True from Approve until the run leaves review, so the button stays busy. */
  readonly approving = computed(() => this.state().approving);
  readonly approveError = computed(() => this.state().approveError);
  /** The API said a swapped layer no longer exists: the blueprint must be read again. */
  readonly needsRefresh = computed(() => this.state().needsRefresh);

  private readonly approvedOnThisVisit = signal(false);
  /**
   * True from an approval made on this visit until its plan has been shown. It lives apart from
   * the draft state because loading the approved blueprint replaces that state.
   */
  readonly approvedHere = this.approvedOnThisVisit.asReadonly();

  async load(projectId: string, runId: string): Promise<void> {
    this.projectId = projectId;
    this.runId = runId;
    this.state.set({ ...INITIAL_STATE, loadStatus: 'loading' });
    await this.read();
  }

  /** Reads the blueprint again and drops the draft ("Refresh blueprint", "Try again"). */
  async refresh(): Promise<void> {
    this.state.set({ ...INITIAL_STATE, loadStatus: 'loading' });
    await this.read();
  }

  /** The run left review (or the page closed): forget the blueprint and the draft. */
  reset(): void {
    this.runId = '';
    this.state.set(INITIAL_STATE);
  }

  /** Marks the layer as reviewed, or takes the mark back. */
  toggleReviewed(layer: string): void {
    this.state.update((current) => ({
      ...current,
      reviewedLayers: current.reviewedLayers.includes(layer)
        ? current.reviewedLayers.filter((existing) => existing !== layer)
        : [...current.reviewedLayers, layer],
    }));
    this.announcer.announce(
      reviewedAnnouncement(this.reviewedCount(), this.state().blueprint?.choices.length ?? 0),
    );
  }

  /** Adds the swap, or replaces the one already made for that layer. */
  swapChoice(swap: ChoiceSwap): void {
    this.state.update((current) => ({
      ...current,
      swaps: [...current.swaps.filter((existing) => existing.layer !== swap.layer), swap],
      approveError: null,
    }));
    this.announcer.announce(
      `${swapSavedAnnouncement(swap.layer)} ${swapsPendingAnnouncement(this.swapCount())}`,
    );
  }

  undoSwap(layer: string): void {
    this.state.update((current) => ({
      ...current,
      swaps: current.swaps.filter((existing) => existing.layer !== layer),
      approveError: null,
    }));
    this.announcer.announce(swapUndoneAnnouncement(layer));
  }

  /** Sends the draft as the decision; on 202 the run is followed while it applies the decision. */
  async approve(): Promise<void> {
    this.patch({ approving: true, approveError: null, needsRefresh: false });
    try {
      await firstValueFrom(
        this.api.decideBlueprint(this.projectId, this.runId, { swaps: this.state().swaps }),
      );
    } catch (error: unknown) {
      this.failApprove(classifyApproveError(error));
      return;
    }
    if (!(await this.planning.followAfterDecision(this.runId))) {
      this.patch({ approving: false, approveError: REFRESH_FAILED_MESSAGE });
      return;
    }
    this.approvedOnThisVisit.set(true);
  }

  /** The plan of the approval made here has been shown; stop waiting for it. */
  acknowledgeApprovedHere(): void {
    this.approvedOnThisVisit.set(false);
  }

  private failApprove(failure: PlanningActionError): void {
    this.patch({
      approving: false,
      approveError: failure.message,
      needsRefresh: failure.effect === 'refreshBlueprint',
    });
    if (failure.effect === 'reload') {
      void this.planning.loadLatest(this.projectId);
    } else if (failure.effect === 'gone') {
      this.planning.markGone();
    }
  }

  private async read(): Promise<void> {
    const runId = this.runId;
    try {
      const blueprint = await firstValueFrom(this.api.getBlueprint(this.projectId, runId));
      this.ifCurrent(runId, { blueprint, loadStatus: 'loaded' });
    } catch (error: unknown) {
      this.ifCurrent(runId, { loadStatus: 'failed', loadError: loadErrorOf(error) });
    }
  }

  /** An answer for a run the user has since left (reset) is dropped. */
  private ifCurrent(runId: string, change: Partial<BlueprintReviewState>): void {
    if (runId === this.runId) {
      this.patch(change);
    }
  }

  private patch(change: Partial<BlueprintReviewState>): void {
    this.state.update((current) => ({ ...current, ...change }));
  }
}

/** What is still open when the user approves; the API decides nothing from it. */
export interface OpenItems {
  readonly gaps: readonly TechChoice[];
  readonly unreviewed: readonly TechChoice[];
  readonly swaps: readonly OpenSwap[];
}

/** A pending swap in the words of the confirm: the layer, what it was and what it becomes. */
export interface OpenSwap {
  readonly layer: string;
  readonly from: string;
  readonly to: string;
}

/** A 409 (`Planning.NoBlueprintYet`) carries the API's own words; anything else is generic. */
function loadErrorOf(error: unknown): string {
  if (error instanceof HttpErrorResponse && error.status === 409) {
    return problemFromError(error)?.detail ?? PLANNING_LOAD_FAILED_MESSAGE;
  }
  return PLANNING_LOAD_FAILED_MESSAGE;
}
