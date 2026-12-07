import { Injectable, computed, inject, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { type PlanVersionComparison, type PlanVersionSummary } from '../models/plan-version.model';
import { DocumentAnnouncer } from './document-announcer.store';
import { PlanApiService } from './plan-api.service';
import { classifyRestoreError, compareErrorMessageOf } from './plan-version-errors';
import { RESTORE_FAILED_MESSAGE, restoredAnnouncement } from './plan-version-messages';
import { PlanStore } from './plan.store';

/** Reading the list of versions. */
export type VersionListStatus = 'idle' | 'loading' | 'loaded' | 'failed';
/** Reading one comparison. */
export type CompareStatus = 'idle' | 'loading' | 'ready' | 'failed';
/** A restore in the versions dialog or the banner. */
export type RestoreStatus = 'idle' | 'busy' | 'error';
/** How a restore ended: the page moves focus and the address by it. */
export type RestoreOutcome = 'restored' | 'stale' | 'failed';

/** The two versions a comparison was asked for, kept so "Try again" asks the same question. */
interface CompareRequest {
  readonly projectId: string;
  readonly fromVersionId: string;
  readonly toVersionId: string;
}

/**
 * The version history of the open project: the list, one comparison and a restore. The API
 * computes every difference and writes the restored version; this store only asks, holds the
 * answer and, after a restore, hands the new version to the plan store. Provided with the plan store.
 */
@Injectable()
export class PlanVersionsStore {
  private readonly api = inject(PlanApiService);
  private readonly plan = inject(PlanStore);
  private readonly announcer = inject(DocumentAnnouncer);
  private readonly versionList = signal<readonly PlanVersionSummary[]>([]);
  private readonly listState = signal<VersionListStatus>('idle');
  private readonly comparisonState = signal<PlanVersionComparison | null>(null);
  private readonly compareState = signal<CompareStatus>('idle');
  private readonly compareFailure = signal<string | null>(null);
  private readonly restoreState = signal<RestoreStatus>('idle');
  private readonly restoreFailure = signal<string | null>(null);
  private readonly staleState = signal(false);
  private compareRequest: CompareRequest | null = null;
  /** Counts the reads and comparisons; an answer is used only if no later one was started. */
  private latestList = 0;
  private latestCompare = 0;

  /** Every version, newest first. */
  readonly versions = this.versionList.asReadonly();
  readonly listStatus = this.listState.asReadonly();
  /** The latest version, or null while the list is not here. */
  readonly current = computed(
    () => this.versionList().find((version) => version.isCurrent) ?? null,
  );
  /** Compare and restore need two versions to choose from. */
  readonly hasSeveralVersions = computed(() => this.versionList().length > 1);
  readonly comparison = this.comparisonState.asReadonly();
  readonly compareStatus = this.compareState.asReadonly();
  readonly compareError = this.compareFailure.asReadonly();
  readonly restoreStatus = this.restoreState.asReadonly();
  readonly restoreError = this.restoreFailure.asReadonly();
  /** True after a restore found the plan had moved on: the dialog offers Reload. */
  readonly isStale = this.staleState.asReadonly();

  /** Reads the list of versions (again). The list on screen stays until the answer is here. */
  async loadList(projectId: string): Promise<void> {
    const read = ++this.latestList;
    this.listState.set('loading');
    try {
      const list = await firstValueFrom(this.api.listVersions(projectId));
      if (read === this.latestList) {
        this.versionList.set(list.versions);
        this.listState.set('loaded');
      }
    } catch {
      if (read === this.latestList) {
        this.listState.set('failed');
      }
    }
  }

  /** Asks what changed between two versions. */
  async compare(projectId: string, fromVersionId: string, toVersionId: string): Promise<void> {
    this.compareRequest = { projectId, fromVersionId, toVersionId };
    await this.readComparison(this.compareRequest);
  }

  /** Asks the last comparison again after a failure. */
  async retryCompare(): Promise<void> {
    if (this.compareRequest !== null) {
      await this.readComparison(this.compareRequest);
    }
  }

  /** The comparison dialog closed: forget it. */
  closeComparison(): void {
    this.latestCompare++;
    this.compareRequest = null;
    this.comparisonState.set(null);
    this.compareFailure.set(null);
    this.compareState.set('idle');
  }

  /** The restore question closed or the dialog opened again: forget the last failure. */
  dismissRestoreError(): void {
    this.restoreState.set('idle');
    this.restoreFailure.set(null);
    this.staleState.set(false);
  }

  /**
   * Makes a frozen copy of an earlier version the latest. The API checks that `currentVersionId`
   * is still the latest (409 otherwise). On success the plan store shows the new version.
   */
  async restore(projectId: string, versionId: string): Promise<RestoreOutcome> {
    if (this.current() === null) {
      await this.loadList(projectId);
    }
    const current = this.current();
    const source = this.versionList().find((version) => version.versionId === versionId);
    if (current === null || source === undefined) {
      return this.failRestore(RESTORE_FAILED_MESSAGE, false);
    }
    this.restoreState.set('busy');
    this.restoreFailure.set(null);
    this.staleState.set(false);
    const sentFilter = this.plan.filter();
    try {
      const restored = await firstValueFrom(
        this.api.restoreVersion(
          projectId,
          versionId,
          { currentVersionId: current.versionId },
          sentFilter,
        ),
      );
      this.restoreState.set('idle');
      this.plan.showRestored(restored, sentFilter);
      this.announcer.announce(restoredAnnouncement(restored.number, source.number), 'success');
      void this.loadList(projectId);
      return 'restored';
    } catch (error: unknown) {
      const failure = classifyRestoreError(error);
      return this.failRestore(failure.message, failure.effect === 'stale');
    }
  }

  /** Forgets everything: the project changed or the plan went away. */
  reset(): void {
    this.latestList++;
    this.versionList.set([]);
    this.listState.set('idle');
    this.closeComparison();
    this.dismissRestoreError();
  }

  private failRestore(message: string, stale: boolean): RestoreOutcome {
    this.restoreState.set('error');
    this.restoreFailure.set(message);
    this.staleState.set(stale);
    return stale ? 'stale' : 'failed';
  }

  private async readComparison(request: CompareRequest): Promise<void> {
    const read = ++this.latestCompare;
    this.compareState.set('loading');
    this.compareFailure.set(null);
    try {
      const comparison = await firstValueFrom(
        this.api.compareVersions(request.projectId, request.fromVersionId, request.toVersionId),
      );
      if (read === this.latestCompare) {
        this.comparisonState.set(comparison);
        this.compareState.set('ready');
      }
    } catch (error: unknown) {
      if (read === this.latestCompare) {
        this.compareFailure.set(compareErrorMessageOf(error));
        this.compareState.set('failed');
      }
    }
  }
}
