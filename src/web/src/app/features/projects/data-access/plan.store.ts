import { Injectable, computed, inject, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import {
  type PlanChartId,
  type PlanFilterQuery,
  type PlanTask,
  type PlanVersion,
} from '../models/plan.model';
import { DocumentAnnouncer } from './document-announcer.store';
import { PlanApiService } from './plan-api.service';
import {
  classifyEstimateError,
  isInvalidFilter,
  isNoPlanYet,
  type EstimateError,
} from './plan-errors';
import {
  estimateSavedAnnouncement,
  FILTER_FAILED_MESSAGE,
  FILTER_INVALID_MESSAGE,
  filterResultAnnouncement,
  planLoadedAnnouncement,
} from './plan-messages';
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
  /** The filters the plan on screen was read with. */
  readonly filter: PlanFilterQuery;
  /** Filters the API could not apply (network or server failure), kept for "Try again". */
  readonly rejectedFilter: PlanFilterQuery | null;
}

const INITIAL_STATE: PlanState = {
  loadStatus: 'idle',
  plan: null,
  editingTaskId: null,
  saving: false,
  fieldError: null,
  alert: null,
  filter: {},
  rejectedFilter: null,
};

function filterAlert(message: string): PlanAlert {
  return { message, detail: null, backToProjects: false };
}

/**
 * The latest plan version of the open project, its filters and the inline estimate edit. The
 * API applies the filters and sends the tree, roll-ups and charts for them; this store only
 * holds what it gets. Every saved edit
 * returns a new version that replaces the old one; the API recalculates the assignments, this
 * store never does. After a conflict or a vanished task it reads the latest version again.
 * Provided by the planning section.
 */
@Injectable()
export class PlanStore {
  private readonly api = inject(PlanApiService);
  private readonly announcer = inject(DocumentAnnouncer);
  private readonly state = signal<PlanState>(INITIAL_STATE);
  /** The charts shown as a table. Kept outside `state`, so it survives `reset()`: a choice for the session. */
  private readonly tableViewCharts = signal<ReadonlySet<PlanChartId>>(new Set());
  private projectId = '';
  /** Counts the reads and estimate edits; an answer is used only if no later one was started. */
  private latestRead = 0;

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

  /** The filters the plan on screen was read with; the filter bar shows these. */
  readonly filter = computed(() => this.state().filter);
  readonly isFiltered = computed(() => Object.values(this.filter()).some((value) => value !== ''));
  /** True after a filter failed for a network or server reason: `retryFilter()` applies it again. */
  readonly canRetryFilter = computed(() => this.state().rejectedFilter !== null);

  /** The tree, for the matching tasks only (an empty list when nothing matches). */
  readonly epics = computed(() => this.plan()?.epics ?? []);
  /** The whole-plan totals, never filtered. */
  readonly totals = computed(() => this.plan()?.totals ?? null);
  /** The choices for the filter controls, always for the whole plan. */
  readonly filterOptions = computed(() => this.plan()?.filterOptions ?? null);
  /** The chart series, for the matching tasks. */
  readonly charts = computed(() => this.plan()?.charts ?? null);
  /** The charts the user chose to read as a table. */
  readonly chartTableViews = this.tableViewCharts.asReadonly();
  /** "Showing {matched} of {total} tasks", both numbers from the API. */
  readonly showing = computed(() => {
    const plan = this.plan();
    return plan === null
      ? null
      : { matched: plan.filter.matchedTaskCount, total: plan.totals.taskCount };
  });
  /** The whole-plan tasks by ID: a story's `taskIds` look up here. */
  readonly tasksById = computed<ReadonlyMap<string, PlanTask>>(
    () => new Map((this.plan()?.tasks ?? []).map((task) => [task.taskId, task])),
  );

  /** Reads the latest version; 404 `Plans.NoPlanYet` is "no plan yet", other failures are retryable. */
  async loadLatest(projectId: string): Promise<void> {
    if (projectId !== this.projectId) {
      this.patch({ filter: {}, rejectedFilter: null });
    }
    this.projectId = projectId;
    this.patch({ alert: null });
    await this.readLatest(projectId);
  }

  /** The run left Plan ready (or the page closed): forget the plan, any edit and the filters. */
  reset(): void {
    this.projectId = '';
    this.latestRead++;
    this.state.set(INITIAL_STATE);
  }

  /**
   * Shows the plan for these filters (an empty query is the whole plan). The API answers each
   * request; only the answer to the latest request is used. Ignored while an estimate is saving.
   * A 400 clears the filters; any other failure keeps the plan on screen and offers `retryFilter()`.
   */
  async applyFilter(query: PlanFilterQuery): Promise<void> {
    const current = this.state().plan;
    if (current === null) {
      return;
    }
    if (this.state().saving) {
      // A new reference makes the filter bar show the applied filters again, not the ignored pick.
      this.patch({ filter: { ...this.state().filter } });
      return;
    }
    await this.readFiltered(current.versionId, query, null);
  }

  /** Shows the whole plan again. */
  async clearFilters(): Promise<void> {
    await this.applyFilter({});
  }

  /** Applies the filters again that failed for a network or server reason. */
  async retryFilter(): Promise<void> {
    const rejected = this.state().rejectedFilter;
    if (rejected !== null) {
      await this.applyFilter(rejected);
    }
  }

  /** Remembers whether a chart shows its table instead of its bars. */
  showChartAsTable(chart: PlanChartId, on: boolean): void {
    this.tableViewCharts.update((current) => {
      const next = new Set(current);
      if (on) {
        next.add(chart);
      } else {
        next.delete(chart);
      }
      return next;
    });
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
    // A filter read still in flight is overtaken by this save: its answer is for the old version.
    this.latestRead++;
    const sentFilter = this.state().filter;
    this.patch({ saving: true, fieldError: null, alert: null, loadStatus: 'loaded' });
    try {
      const next = await firstValueFrom(
        this.api.changeEstimate(
          this.projectId,
          current.versionId,
          { taskId, estimatedHours },
          sentFilter,
        ),
      );
      // The 201 is already the filtered view of the new version, for the filters sent with it. The
      // new reference makes the filter bar show them, whatever was picked while the save ran.
      this.latestRead++;
      this.patch({
        plan: next,
        filter: { ...sentFilter },
        loadStatus: 'loaded',
        editingTaskId: null,
        saving: false,
      });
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
    const read = ++this.latestRead;
    this.patch({ loadStatus: 'loading' });
    try {
      const plan = await firstValueFrom(this.api.getLatest(projectId, this.state().filter));
      this.ifLatest(read, { plan, loadStatus: 'loaded', editingTaskId: null });
    } catch (error: unknown) {
      const notFound = isNoPlanYet(error);
      this.ifLatest(
        read,
        notFound ? { plan: null, loadStatus: 'notFound' } : { loadStatus: 'failed' },
      );
    }
  }

  /** `alertAfter` is shown with the answer; the plan on screen stays until then. */
  private async readFiltered(
    versionId: string,
    query: PlanFilterQuery,
    alertAfter: PlanAlert | null,
  ): Promise<void> {
    const read = ++this.latestRead;
    this.patch({ loadStatus: 'loading', alert: null, rejectedFilter: null });
    try {
      const plan = await firstValueFrom(this.api.get(this.projectId, versionId, query));
      const used = this.ifLatest(read, {
        plan,
        filter: query,
        loadStatus: 'loaded',
        editingTaskId: null,
        alert: alertAfter,
      });
      if (used && Object.keys(query).length > 0) {
        this.announcer.announce(filterResultAnnouncement(plan.filter.matchedTaskCount));
      }
    } catch (error: unknown) {
      if (read !== this.latestRead) {
        return;
      }
      if (isInvalidFilter(error)) {
        await this.readFiltered(versionId, {}, filterAlert(FILTER_INVALID_MESSAGE));
        return;
      }
      // A new filter reference makes the filter bar show the applied filters, not the failed ones.
      this.patch({
        loadStatus: 'loaded',
        filter: { ...this.state().filter },
        alert: filterAlert(FILTER_FAILED_MESSAGE),
        rejectedFilter: query,
      });
    }
  }

  /** The answer to a read that a later read or edit, or a reset, has overtaken is dropped. */
  private ifLatest(read: number, change: Partial<PlanState>): boolean {
    if (read !== this.latestRead) {
      return false;
    }
    this.patch(change);
    return true;
  }

  private patch(change: Partial<PlanState>): void {
    this.state.update((current) => ({ ...current, ...change }));
  }
}
