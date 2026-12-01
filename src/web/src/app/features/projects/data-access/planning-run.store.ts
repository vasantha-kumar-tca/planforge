import { HttpErrorResponse } from '@angular/common/http';
import { DestroyRef, Injectable, computed, inject, signal } from '@angular/core';
import { firstValueFrom, type Subscription } from 'rxjs';
import { type PlanningRun } from '../models/planning.model';
import { DocumentAnnouncer } from './document-announcer.store';
import {
  classifyRetryError,
  classifyStartError,
  type PlanningActionError,
} from './planning-errors';
import { PlanningApiService } from './planning-api.service';
import { PlanningEventsService } from './planning-events.service';
import {
  ANALYSING_ANNOUNCEMENT,
  BLUEPRINT_APPROVED_ANNOUNCEMENT,
  BLUEPRINT_READY_ANNOUNCEMENT,
  DESIGNING_ANNOUNCEMENT,
  PROGRESS_LOST_ANNOUNCEMENT,
  REFRESH_FAILED_MESSAGE,
  RUN_GONE_MESSAGE,
} from './planning-messages';
import { type LoadStatus } from './projects-outcomes';

/** Whether the live stream is open, dropped and retrying, or given up. */
export type StreamState = 'live' | 'reconnecting' | 'lost';

/** The action in flight, so its button can show it is busy. */
export type PlanningBusy = 'starting' | 'retrying' | 'refreshing';

interface PlanningRunState {
  readonly loadStatus: LoadStatus;
  readonly run: PlanningRun | null;
  readonly streamState: StreamState;
  readonly busy: PlanningBusy | null;
  readonly error: string | null;
  readonly notResumable: boolean;
}

const INITIAL_STATE: PlanningRunState = {
  loadStatus: 'idle',
  run: null,
  streamState: 'live',
  busy: null,
  error: null,
  notResumable: false,
};

/**
 * The latest planning run of the open project: loads it, starts, retries and refreshes it, and
 * follows it live while it is Running. The stream closes when the run waits for the user or
 * ends; every action that makes the run Running again opens a new one. Provided by the page.
 */
@Injectable()
export class PlanningRunStore {
  private readonly api = inject(PlanningApiService);
  private readonly events = inject(PlanningEventsService);
  private readonly announcer = inject(DocumentAnnouncer);
  private readonly state = signal<PlanningRunState>(INITIAL_STATE);
  private projectId = '';
  private stream: Subscription | null = null;

  readonly loadStatus = computed(() => this.state().loadStatus);
  /** The latest run, or null when the project has none (or it no longer exists). */
  readonly run = computed(() => this.state().run);
  readonly streamState = computed(() => this.state().streamState);
  readonly busy = computed(() => this.state().busy);
  /** The message of the last failed action, shown where the action was taken. */
  readonly error = computed(() => this.state().error);
  /** True once the API said this failed run cannot be resumed: Retry gives way to a new run. */
  readonly notResumable = computed(() => this.state().notResumable);

  constructor() {
    inject(DestroyRef).onDestroy(() => {
      this.stopStream();
    });
  }

  /** Reads the latest run of a project; "no run yet" is the empty state, not an error. */
  async loadLatest(projectId: string): Promise<void> {
    this.projectId = projectId;
    if (this.state().run === null) {
      this.patch({ loadStatus: 'loading' });
    }
    try {
      this.showRun(await firstValueFrom(this.api.getLatest(projectId)));
    } catch (error: unknown) {
      this.failLoad(error);
    }
  }

  async startRun(): Promise<void> {
    await this.accept('starting', () => this.api.startRun(this.projectId), classifyStartError);
  }

  /** Same call as {@link startRun}, for a finished or failed run. */
  async startNewRun(): Promise<void> {
    await this.startRun();
  }

  async retry(): Promise<void> {
    const runId = this.state().run?.runId;
    if (runId === undefined) {
      return;
    }
    await this.accept('retrying', () => this.api.retry(this.projectId, runId), classifyRetryError);
  }

  /**
   * Called after a decision was accepted: shows the run as the API now has it and follows it.
   * Returns false when the run could not be read, so the caller can say so.
   */
  async followAfterDecision(runId: string): Promise<boolean> {
    try {
      await this.adopt(runId, true);
      return true;
    } catch {
      this.patch({ error: REFRESH_FAILED_MESSAGE });
      return false;
    }
  }

  /** Reads the run again, then follows it live if it is still Running. */
  async refreshStatus(): Promise<void> {
    const runId = this.state().run?.runId;
    if (runId === undefined) {
      return;
    }
    this.patch({ busy: 'refreshing', error: null });
    try {
      await this.adopt(runId, false);
    } catch (error: unknown) {
      if (isNotFound(error)) {
        this.markGone();
      } else {
        this.patch({ error: REFRESH_FAILED_MESSAGE });
      }
    } finally {
      this.patch({ busy: null });
    }
  }

  /** The run is gone: back to the empty state with the reason. */
  markGone(): void {
    this.stopStream();
    this.patch({ run: null, loadStatus: 'loaded', error: RUN_GONE_MESSAGE });
  }

  private async accept(
    busy: PlanningBusy,
    send: () => ReturnType<PlanningApiService['startRun']>,
    classify: (error: unknown) => PlanningActionError,
  ): Promise<void> {
    this.patch({ busy, error: null });
    try {
      const { runId } = await firstValueFrom(send());
      await this.adopt(runId, true);
    } catch (error: unknown) {
      this.applyActionError(classify(error));
    } finally {
      this.patch({ busy: null });
    }
  }

  private applyActionError(failure: PlanningActionError): void {
    this.patch({ error: failure.message });
    if (failure.effect === 'reload') {
      void this.loadLatest(this.projectId);
    } else if (failure.effect === 'gone') {
      this.markGone();
    } else if (failure.effect === 'notResumable') {
      this.patch({ notResumable: true });
    }
  }

  private async adopt(runId: string, announce: boolean): Promise<void> {
    const run = await firstValueFrom(this.api.getRun(this.projectId, runId));
    this.showRun(run, announce);
  }

  private showRun(run: PlanningRun, announce = false): void {
    const previous = this.state().run;
    const sameRun = previous?.runId === run.runId;
    this.patch({
      run,
      loadStatus: 'loaded',
      notResumable: sameRun && run.status === 'Failed' && this.state().notResumable,
    });
    if (announce) {
      this.announceChange(previous, run);
    }
    if (run.status === 'Running') {
      this.follow(run.runId);
    }
  }

  private follow(runId: string): void {
    this.stopStream();
    this.patch({ streamState: 'live' });
    this.stream = this.events.watch(this.projectId, runId).subscribe({
      next: (event) => {
        if (event.kind === 'reconnecting') {
          this.patch({ streamState: 'reconnecting' });
          return;
        }
        const previous = this.state().run;
        this.patch({ run: event.run, streamState: 'live' });
        this.announceChange(previous, event.run);
      },
      error: () => {
        this.patch({ streamState: 'lost' });
        this.announcer.announce(PROGRESS_LOST_ANNOUNCEMENT);
      },
    });
  }

  private stopStream(): void {
    this.stream?.unsubscribe();
    this.stream = null;
  }

  /** Says only the moments the UX spec lists; chunk counts are never announced. */
  private announceChange(previous: PlanningRun | null, run: PlanningRun): void {
    const started = previous?.runId !== run.runId;
    if (run.status === 'Running') {
      if (started && run.stage === 'Analysing') {
        this.announcer.announce(ANALYSING_ANNOUNCEMENT);
      } else if (run.stage === 'DesigningBlueprint' && previous?.stage !== run.stage) {
        this.announcer.announce(DESIGNING_ANNOUNCEMENT);
      }
    } else if (previous?.status !== run.status) {
      this.announceStatus(run);
    }
  }

  private announceStatus(run: PlanningRun): void {
    if (run.status === 'AwaitingBlueprintReview') {
      this.announcer.announce(BLUEPRINT_READY_ANNOUNCEMENT);
    } else if (run.status === 'BlueprintApproved') {
      this.announcer.announce(BLUEPRINT_APPROVED_ANNOUNCEMENT, 'success');
    }
  }

  private failLoad(error: unknown): void {
    if (error instanceof HttpErrorResponse && error.status === 404) {
      this.stopStream();
      this.patch({ run: null, loadStatus: 'loaded' });
      return;
    }
    this.patch({ loadStatus: 'failed' });
  }

  private patch(change: Partial<PlanningRunState>): void {
    this.state.update((current) => ({ ...current, ...change }));
  }
}

function isNotFound(error: unknown): boolean {
  return error instanceof HttpErrorResponse && error.status === 404;
}
