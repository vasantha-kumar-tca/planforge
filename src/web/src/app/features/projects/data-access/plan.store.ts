import { Injectable, computed, inject, signal } from '@angular/core';
import { firstValueFrom, type Observable } from 'rxjs';
import { type PlanFilterQuery, type PlanVersion } from '../models/plan.model';
import { DocumentAnnouncer, type AnnouncementKind } from './document-announcer.store';
import { PlanApiService } from './plan-api.service';
import { showingOf, tasksByIdOf } from './plan-projections';
import { isVersionMissing } from './plan-version-errors';
import {
  classifyEstimateError,
  classifyPlanWriteError,
  isInvalidFilter,
  isNoPlanYet,
  type EstimateError,
  type PlanWriteKind,
} from './plan-errors';
import {
  estimateSavedAnnouncement,
  filterResultAnnouncement,
  pinSavedAnnouncement,
  planLoadedAnnouncement,
  suggestionAppliedConfirmation,
} from './plan-messages';
import {
  alertOf,
  FILTER_FAILED_ALERT,
  FILTER_INVALID_ALERT,
  INITIAL_PLAN_STATE,
  WRITE_IDLE,
  writeFinished,
  writeStarted,
  type EstimateOutcome,
  type PlanAlert,
  type PlanState,
} from './plan-store-state';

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
  private readonly state = signal<PlanState>(INITIAL_PLAN_STATE);
  private projectId = '';
  /** Counts the reads and estimate edits; an answer is used only if no later one was started. */
  private latestRead = 0;

  readonly loadStatus = computed(() => this.state().loadStatus);
  /** The version on screen. It stays while a newer one loads, so the table does not flash. */
  readonly plan = computed(() => this.state().plan);
  /** True when an older version is on screen: it can be looked at, never changed. */
  readonly isReadOnly = computed(() => this.plan()?.isCurrent === false);
  /** The version asked for in the address is not in this project. */
  readonly versionMissing = computed(() => this.state().versionMissing);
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
  /** The choices for the filter controls, always for the whole plan. */
  readonly filterOptions = computed(() => this.plan()?.filterOptions ?? null);
  /** "Showing {matched} of {total} tasks", both numbers from the API. */
  readonly showing = computed(() => showingOf(this.plan()));
  /** The whole-plan tasks by ID: a story's `taskIds` look up here. */
  readonly tasksById = computed(() => tasksByIdOf(this.plan()));

  /** The suggestion being applied. */
  readonly applyingId = computed(() => this.state().applyingId);
  readonly pinningTaskId = computed(() => this.state().pinningTaskId);
  readonly pinError = computed(() => this.state().pinError);
  readonly applyError = computed(() => this.state().applyError);

  /** Reads the latest version; 404 `Plans.NoPlanYet` is "no plan yet", other failures are retryable. */
  async loadLatest(projectId: string): Promise<void> {
    if (projectId !== this.projectId) {
      this.patch({ filter: {}, rejectedFilter: null });
    }
    this.projectId = projectId;
    this.patch({ alert: null, versionMissing: false });
    await this.readLatest(projectId);
  }

  /**
   * Reads one version for looking at only (the filters stay). A 404 means it is not in this project:
   * `versionMissing` is set and the plan on screen is kept for "Back to current version".
   */
  async loadVersion(projectId: string, versionId: string): Promise<void> {
    this.projectId = projectId;
    this.patch({ alert: null, versionMissing: false });
    await this.read(this.api.get(projectId, versionId, this.state().filter), (error) =>
      isVersionMissing(error)
        ? { loadStatus: 'loaded', versionMissing: true }
        : { loadStatus: 'failed' },
    );
  }

  /** A restore made this version the latest: it replaces the plan on screen. `sentFilter` is what the restore was asked with. */
  showRestored(restored: PlanVersion, sentFilter: PlanFilterQuery): void {
    this.finishWrite(restored, sentFilter, { versionMissing: false });
  }

  /** The run left Plan ready (or the page closed): forget the plan, any edit and the filters. */
  reset(): void {
    this.projectId = '';
    this.latestRead++;
    this.state.set(INITIAL_PLAN_STATE);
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

  /** The pin dialog closed without saving: its message goes with it. */
  dismissPinError(): void {
    this.patch({ pinError: null });
  }

  /**
   * Pins a task to a person (a repin too), or unpins it when `memberId` is null. `announceAs` is
   * `notice` when a dialog is open, so the saved line is only spoken and no toast hides under its backdrop.
   */
  async changePin(
    taskId: string,
    memberId: string | null,
    announceAs: AnnouncementKind = 'success',
  ): Promise<EstimateOutcome> {
    const current = this.state().plan;
    if (current === null) {
      return 'failed';
    }
    const kind: PlanWriteKind = memberId === null ? 'unpin' : 'pin';
    const sentFilter = this.beginWrite({ pinningTaskId: taskId });
    try {
      const next = await firstValueFrom(
        this.api.changePin(this.projectId, current.versionId, { taskId, memberId }, sentFilter),
      );
      this.finishWrite(next, sentFilter, { pinningTaskId: null });
      this.announcer.announce(pinSavedAnnouncement(next, taskId, memberId), announceAs);
      return 'saved';
    } catch (error: unknown) {
      const failure = classifyPlanWriteError(error, kind);
      const inline = (message: string): Partial<PlanState> =>
        kind === 'pin' ? { pinError: message } : { alert: { ...alertOf(failure), message } };
      return await this.failWrite(failure, inline);
    }
  }

  /** Applies a suggestion: the API pins its tasks (`pinnedTaskIds`, for the way to undo it) and sends the new version. */
  async applySuggestion(
    suggestionId: string,
    pinnedTaskIds: readonly string[],
  ): Promise<EstimateOutcome> {
    const current = this.state().plan;
    if (current === null) {
      return 'failed';
    }
    const sentFilter = this.beginWrite({ applyingId: suggestionId });
    try {
      const next = await firstValueFrom(
        this.api.applySuggestion(this.projectId, current.versionId, suggestionId, sentFilter),
      );
      this.finishWrite(next, sentFilter, { applyingId: null });
      this.announcer.announce(
        suggestionAppliedConfirmation(suggestionId, next.number, pinnedTaskIds),
        'success',
      );
      return 'saved';
    } catch (error: unknown) {
      return await this.failWrite(classifyPlanWriteError(error, 'apply'), (message) => ({
        applyError: { suggestionId, message },
      }));
    }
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

  /** Sends the new estimate; the answer is a new version, or a message for the user. It is edited in the node dialog, so the saved line is only spoken, never a toast. */
  async changeEstimate(taskId: string, estimatedHours: number): Promise<EstimateOutcome> {
    const current = this.state().plan;
    if (current === null) {
      return 'failed';
    }
    // A filter read still in flight is overtaken by this save: its answer is for the old version.
    const sentFilter = this.beginWrite({});
    try {
      const next = await firstValueFrom(
        this.api.changeEstimate(
          this.projectId,
          current.versionId,
          { taskId, estimatedHours },
          sentFilter,
        ),
      );
      this.finishWrite(next, sentFilter, {});
      this.announcer.announce(estimateSavedAnnouncement(next.number), 'notice');
      return 'saved';
    } catch (error: unknown) {
      const failure = classifyEstimateError(error);
      return await this.failWrite(failure, (message) =>
        failure.effect === 'invalid' ? { fieldError: message } : { alert: alertOf(failure) },
      );
    }
  }

  /** A write that failed: `inline` is where the message goes for a 400 or a network failure. */
  private async failWrite(
    failure: EstimateError,
    inline: (message: string) => Partial<PlanState>,
  ): Promise<EstimateOutcome> {
    if (failure.effect === 'invalid' || failure.effect === 'failed') {
      this.patch({ ...WRITE_IDLE, ...inline(failure.message) });
      return failure.effect;
    }
    return await this.leaveWrite(failure);
  }

  /** The version moved on or the project is gone: say so, and read the latest version if it moved. */
  private async leaveWrite(failure: EstimateError): Promise<EstimateOutcome> {
    const alert = alertOf(failure);
    const idle = { ...WRITE_IDLE, editingTaskId: null };
    if (failure.effect === 'gone') {
      this.patch({ ...idle, alert: { ...alert, backToProjects: true } });
      return 'gone';
    }
    this.patch({ ...idle, alert });
    await this.readLatest(this.projectId);
    const reloaded = this.state().plan;
    if (this.state().loadStatus === 'loaded' && reloaded !== null) {
      this.announcer.announce(planLoadedAnnouncement(reloaded.number));
    }
    return 'reloaded';
  }

  /** Starts a write: a read in flight is overtaken. Returns the filter that is sent with it. */
  private beginWrite(busy: Partial<PlanState>): PlanFilterQuery {
    this.latestRead++;
    this.patch(writeStarted(busy));
    return this.state().filter;
  }

  private finishWrite(
    next: PlanVersion,
    sentFilter: PlanFilterQuery,
    done: Partial<PlanState>,
  ): void {
    this.latestRead++;
    this.patch(writeFinished(next, sentFilter, done));
  }

  private async readLatest(projectId: string): Promise<void> {
    await this.read(this.api.getLatest(projectId, this.state().filter), (error) =>
      isNoPlanYet(error) ? { plan: null, loadStatus: 'notFound' } : { loadStatus: 'failed' },
    );
  }

  /** Reads one version into the state; a read that a later one overtook is dropped. */
  private async read(
    request: Observable<PlanVersion>,
    failed: (error: unknown) => Partial<PlanState>,
  ): Promise<void> {
    const read = ++this.latestRead;
    this.patch({ loadStatus: 'loading' });
    try {
      const plan = await firstValueFrom(request);
      this.ifLatest(read, { plan, loadStatus: 'loaded', editingTaskId: null });
    } catch (error: unknown) {
      this.ifLatest(read, failed(error));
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
        await this.readFiltered(versionId, {}, FILTER_INVALID_ALERT);
        return;
      }
      // A new filter reference makes the filter bar show the applied filters, not the failed ones.
      this.patch({
        loadStatus: 'loaded',
        filter: { ...this.state().filter },
        alert: FILTER_FAILED_ALERT,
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
