import { Injectable, computed, inject, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import {
  type PlanRisks,
  type RisksUnavailableReason,
  type RisksViewState,
} from '../models/risk.model';
import { DocumentAnnouncer } from './document-announcer.store';
import { PlanApiService } from './plan-api.service';
import { isRiskReviewVersionGone, risksUnavailableReasonOf } from './plan-errors';
import {
  RISKS_READY_ANNOUNCEMENT,
  RISKS_UNAVAILABLE_ANNOUNCEMENT,
  RISKS_WRITING_ANNOUNCEMENT,
} from './plan-messages';
import { PlanStore } from './plan.store';

const MAX_LATEST_PLAN_READS = 1;
const NO_FINDINGS: ReadonlySet<string> = new Set();

/** The request for the explanations of one version: the answer, or why there is none. */
interface RisksRequest {
  readonly versionId: string;
  readonly status: 'loading' | 'ready' | 'unavailable';
  readonly risks: PlanRisks | null;
  readonly reason: RisksUnavailableReason | null;
}

/**
 * The gaps and risks of the plan version on screen. The API finds them (they come with the
 * version); the reviewer's explanations and Hire or Upskill choices arrive with one request per
 * version, which this store sends, holds and words for the screen. It compares nothing with a
 * threshold. Provided with the plan store.
 */
@Injectable()
export class PlanRisksStore {
  private readonly api = inject(PlanApiService);
  private readonly plan = inject(PlanStore);
  private readonly announcer = inject(DocumentAnnouncer);
  private readonly request = signal<RisksRequest | null>(null);
  /** The choice the user made per project, kept for the session: open by default only when there are findings. */
  private readonly choiceByProjectId = signal<ReadonlyMap<string, boolean>>(new Map());
  /** The findings whose task list the user opened, for one plan version only. */
  private readonly opened = signal<{
    readonly versionId: string;
    readonly findingIds: ReadonlySet<string>;
  } | null>(null);
  /** Counts the requests; only the latest answer is used. */
  private latestRead = 0;
  /** Versions found gone since the last answer; one re-read of the latest plan is allowed. */
  private versionsGone = 0;

  /** The findings of the version on screen: the answer to the request when it is here, else the version's own. */
  readonly risks = computed<PlanRisks | null>(() => {
    const plan = this.plan.plan();
    if (plan === null) {
      return null;
    }
    const request = this.request();
    return request?.versionId === plan.versionId && request.risks !== null
      ? request.risks
      : plan.risks;
  });
  readonly viewState = computed<RisksViewState>(() => {
    const risks = this.risks();
    const request = this.request();
    if (risks === null) {
      return 'loading';
    }
    // An older version shows its findings as they are: explanations are written for the current one.
    if (risks.reviewStatus === 'Ready' || this.plan.isReadOnly()) {
      return 'ready';
    }
    return request?.versionId === risks.versionId && request.status === 'unavailable'
      ? 'unavailable'
      : 'loading';
  });
  /** Why there are no explanations: not set up (no retry) or failed (retry), else null. */
  readonly unavailableReason = computed<RisksUnavailableReason | null>(() =>
    this.viewState() === 'unavailable' ? (this.request()?.reason ?? 'Failed') : null,
  );
  /** All findings of the version on screen; the "Gaps and risks (n)" count. */
  readonly total = computed(() => {
    const summary = this.risks()?.summary;
    return summary === undefined
      ? 0
      : summary.unassignableCount +
          summary.overloadedCount +
          summary.busFactorCount +
          summary.bottleneckCount;
  });

  /**
   * The findings whose task list is open. A finding ID names a finding of one version, so a new
   * version starts with every list closed.
   */
  readonly openFindingIds = computed<ReadonlySet<string>>(() => {
    const opened = this.opened();
    return opened !== null && opened.versionId === this.plan.plan()?.versionId
      ? opened.findingIds
      : NO_FINDINGS;
  });

  /** Asks for the explanations of the version on screen, unless it has them, was already asked, or is an older version (no model request is sent for those). */
  async requestForVersionOnScreen(projectId: string): Promise<void> {
    const plan = this.plan.plan();
    if (
      plan === null ||
      !plan.isCurrent ||
      plan.risks.reviewStatus === 'Ready' ||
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
      this.versionsGone = 0;
      await this.fetch(projectId, plan.versionId);
    }
  }

  /** Whether the region of the project is open. Read it inside a `computed` to follow changes. */
  isExpanded(projectId: string): boolean {
    return this.choiceByProjectId().get(projectId) ?? this.total() > 0;
  }

  setExpanded(projectId: string, open: boolean): void {
    this.choiceByProjectId.update((choices) => new Map(choices).set(projectId, open));
  }

  /** Opens the task list of a finding, or closes it when it is open. */
  toggleFinding(findingId: string): void {
    const versionId = this.plan.plan()?.versionId;
    if (versionId === undefined) {
      return;
    }
    const findingIds = new Set(this.openFindingIds());
    if (!findingIds.delete(findingId)) {
      findingIds.add(findingId);
    }
    this.opened.set({ versionId, findingIds });
  }

  /** The run left Plan ready: forget the request and any answer still on its way. */
  reset(): void {
    this.latestRead++;
    this.versionsGone = 0;
    this.request.set(null);
    this.opened.set(null);
  }

  private async fetch(projectId: string, versionId: string): Promise<void> {
    const read = ++this.latestRead;
    this.request.set({ versionId, status: 'loading', risks: null, reason: null });
    this.announcer.announce(RISKS_WRITING_ANNOUNCEMENT);
    try {
      const risks = await firstValueFrom(this.api.requestRiskReview(projectId, versionId));
      if (read === this.latestRead && risks.versionId === this.plan.plan()?.versionId) {
        this.versionsGone = 0;
        this.request.set({ versionId, status: 'ready', risks, reason: null });
        this.announcer.announce(RISKS_READY_ANNOUNCEMENT);
      }
    } catch (error: unknown) {
      if (read === this.latestRead) {
        await this.failed(projectId, versionId, error);
      }
    }
  }

  /**
   * A 404 means the version moved on: read the latest plan, whose version is asked for in turn.
   * That happens once; a second 404 in a row is shown as a failure.
   */
  private async failed(projectId: string, versionId: string, error: unknown): Promise<void> {
    if (isRiskReviewVersionGone(error) && this.versionsGone < MAX_LATEST_PLAN_READS) {
      this.versionsGone++;
      this.request.set(null);
      await this.plan.loadLatest(projectId);
      return;
    }
    const reason = risksUnavailableReasonOf(error);
    this.request.set({ versionId, status: 'unavailable', risks: null, reason });
    this.announcer.announce(RISKS_UNAVAILABLE_ANNOUNCEMENT, 'notice');
  }
}
