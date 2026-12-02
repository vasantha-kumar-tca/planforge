import { Injectable, computed, inject, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { type PlanVersion } from '../models/plan.model';
import { DocumentAnnouncer } from './document-announcer.store';
import { PlanApiService } from './plan-api.service';
import { classifyEstimateError, isNoPlanYet, type EstimateError } from './plan-errors';
import { estimateSavedAnnouncement, planLoadedAnnouncement } from './plan-messages';
import { type LoadStatus } from './projects-outcomes';

/** What happened to an estimate change: the page moves focus differently for each. */
export type EstimateOutcome = 'saved' | 'invalid' | 'reloaded' | 'failed' | 'gone';

/** A message above the task table, with the API's own words below it when it gave some. */
export interface PlanAlert {
  readonly message: string;
  readonly detail: string | null;
  /** The project is gone: the alert offers a link back to the projects. */
  readonly backToProjects: boolean;
}

interface PlanState {
  readonly loadStatus: LoadStatus;
  readonly plan: PlanVersion | null;
  readonly editingTaskId: string | null;
  readonly saving: boolean;
  readonly fieldError: string | null;
  readonly alert: PlanAlert | null;
}

const INITIAL_STATE: PlanState = {
  loadStatus: 'idle',
  plan: null,
  editingTaskId: null,
  saving: false,
  fieldError: null,
  alert: null,
};

/**
 * The latest plan version of the open project and the inline estimate edit. Every saved edit
 * returns a new version that replaces the old one; the API recalculates the assignments, this
 * store never does. After a conflict or a vanished task it reads the latest version again.
 * Provided by the planning section.
 */
@Injectable()
export class PlanStore {
  private readonly api = inject(PlanApiService);
  private readonly announcer = inject(DocumentAnnouncer);
  private readonly state = signal<PlanState>(INITIAL_STATE);
  private projectId = '';

  readonly loadStatus = computed(() => this.state().loadStatus);
  /** The version on screen. It stays while a newer one loads, so the table does not flash. */
  readonly plan = computed(() => this.state().plan);
  /** True while the latest version is read again and an older one is still shown. */
  readonly reloading = computed(
    () => this.state().loadStatus === 'loading' && this.plan() !== null,
  );
  /** The task whose hours are being edited, or null. */
  readonly editingTaskId = computed(() => this.state().editingTaskId);
  readonly saving = computed(() => this.state().saving);
  /** The message under the hours field (a 400). */
  readonly fieldError = computed(() => this.state().fieldError);
  readonly alert = computed(() => this.state().alert);

  /** Reads the latest version; 404 `Plans.NoPlanYet` is "no plan yet", other failures are retryable. */
  async loadLatest(projectId: string): Promise<void> {
    this.projectId = projectId;
    this.patch({ alert: null });
    await this.readLatest(projectId);
  }

  /** The run left Plan ready (or the page closed): forget the plan and any edit. */
  reset(): void {
    this.projectId = '';
    this.state.set(INITIAL_STATE);
  }

  startEdit(taskId: string): void {
    this.patch({ editingTaskId: taskId, fieldError: null });
  }

  /** Closes the editor and drops the typed value. Ignored while a save is in flight. */
  cancelEdit(): void {
    if (!this.state().saving) {
      this.patch({ editingTaskId: null, fieldError: null });
    }
  }

  /** Sends the new estimate; the answer is a new version, or a message for the user. */
  async changeEstimate(taskId: string, estimatedHours: number): Promise<EstimateOutcome> {
    const current = this.state().plan;
    if (current === null) {
      return 'failed';
    }
    this.patch({ saving: true, fieldError: null, alert: null });
    try {
      const next = await firstValueFrom(
        this.api.changeEstimate(this.projectId, current.versionId, { taskId, estimatedHours }),
      );
      this.patch({ plan: next, editingTaskId: null, saving: false });
      this.announcer.announce(estimateSavedAnnouncement(next.number), 'success');
      return 'saved';
    } catch (error: unknown) {
      return await this.failEstimate(classifyEstimateError(error));
    }
  }

  private async failEstimate(failure: EstimateError): Promise<EstimateOutcome> {
    if (failure.effect === 'invalid') {
      this.patch({ saving: false, fieldError: failure.message });
      return 'invalid';
    }
    const alert = { message: failure.message, detail: failure.detail, backToProjects: false };
    if (failure.effect === 'failed') {
      this.patch({ saving: false, alert });
      return 'failed';
    }
    if (failure.effect === 'gone') {
      this.patch({ saving: false, editingTaskId: null, alert: { ...alert, backToProjects: true } });
      return 'gone';
    }
    this.patch({ saving: false, editingTaskId: null, alert });
    await this.readLatest(this.projectId);
    const reloaded = this.state().plan;
    if (this.state().loadStatus === 'loaded' && reloaded !== null) {
      this.announcer.announce(planLoadedAnnouncement(reloaded.number));
    }
    return 'reloaded';
  }

  private async readLatest(projectId: string): Promise<void> {
    this.patch({ loadStatus: 'loading' });
    try {
      const plan = await firstValueFrom(this.api.getLatest(projectId));
      this.ifCurrent(projectId, { plan, loadStatus: 'loaded', editingTaskId: null });
    } catch (error: unknown) {
      const notFound = isNoPlanYet(error);
      this.ifCurrent(
        projectId,
        notFound ? { plan: null, loadStatus: 'notFound' } : { loadStatus: 'failed' },
      );
    }
  }

  /** An answer for a project the user has since left (reset) is dropped. */
  private ifCurrent(projectId: string, change: Partial<PlanState>): void {
    if (projectId === this.projectId) {
      this.patch(change);
    }
  }

  private patch(change: Partial<PlanState>): void {
    this.state.update((current) => ({ ...current, ...change }));
  }
}
