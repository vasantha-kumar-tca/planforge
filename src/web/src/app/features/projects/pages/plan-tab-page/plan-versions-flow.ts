import {
  ElementRef,
  Injectable,
  Injector,
  afterNextRender,
  computed,
  effect,
  inject,
  signal,
  untracked,
  type Signal,
} from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { ActivatedRoute, Router } from '@angular/router';
import { DocumentAnnouncer } from '../../data-access/document-announcer.store';
import { PlanStore } from '../../data-access/plan.store';
import {
  BACK_TO_CURRENT_LABEL,
  EXPLANATIONS_FOR_CURRENT_ONLY_MESSAGE,
  VERSION_MISSING_HEADING,
  VERSION_MISSING_MESSAGE,
  restoreHeading,
  restoreMessage,
  viewingAnnouncement,
} from '../../data-access/plan-version-messages';
import { type PlanView } from '../../plan-page-view';
import { PlanCommentaryStore } from '../../data-access/plan-commentary.store';
import { PlanRisksStore } from '../../data-access/plan-risks.store';
import { PlanVersionsStore } from '../../data-access/plan-versions.store';
import { type CompareChoice } from '../../components/plan-versions-dialog/plan-versions-dialog.component';

/** The query parameter that names the older version on screen. Absent means the current one. */
export const VERSION_PARAM = 'version';

/**
 * What the Plan tab does with plan versions: the versions dialog, the comparison, viewing an older
 * version (`?version=` is the one source of truth), and restoring one. It moves focus after each
 * step. Provided by the Plan tab page, whose Versions button it finds by its data attribute.
 */
@Injectable()
export class PlanVersionsFlow {
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);
  private readonly injector = inject(Injector);
  private readonly plan = inject(PlanStore);
  private readonly versions = inject(PlanVersionsStore);
  private readonly commentary = inject(PlanCommentaryStore);
  private readonly risks = inject(PlanRisksStore);
  private readonly announcer = inject(DocumentAnnouncer);
  private readonly params = toSignal(this.route.queryParamMap, {
    initialValue: this.route.snapshot.queryParamMap,
  });
  private readonly listOpen = signal(false);
  private readonly compareOpen = signal(false);
  private readonly bannerRestoreOpen = signal(false);

  /** The older version named by the address, or null. */
  readonly versionId = computed(() => this.params().get(VERSION_PARAM));
  /** The number of the newest version: the list knows it; before the list is read, the plan on screen. */
  readonly latestNumber = computed(
    () => this.versions.current()?.number ?? this.plan.plan()?.number ?? 0,
  );
  /** "Version 3", the number of the version on screen. */
  readonly versionLabel = computed(() => {
    const number = this.plan.plan()?.number;
    return number === undefined ? '' : `Version ${String(number)}`;
  });
  /** An older version shows only the explanations stored for it; missing ones get a note, no request. */
  readonly explanationsMissing = computed(
    () =>
      this.plan.isReadOnly() &&
      (this.commentary.viewState() !== 'ready' || this.risks.risks()?.reviewStatus !== 'Ready'),
  );
  /** The tag beside it: "Current" or "Read-only". */
  readonly stateTag = computed(() => (this.plan.isReadOnly() ? 'Read-only' : 'Current'));
  readonly restoreHeading = computed(() => restoreHeading(this.plan.plan()?.number ?? 0));
  readonly restoreText = computed(() =>
    restoreMessage(this.plan.plan()?.number ?? 0, this.latestNumber() + 1, this.latestNumber()),
  );
  readonly missingHeading = VERSION_MISSING_HEADING;
  readonly missingMessage = VERSION_MISSING_MESSAGE;
  readonly backLabel = BACK_TO_CURRENT_LABEL;
  readonly explanationsNote = EXPLANATIONS_FOR_CURRENT_ONLY_MESSAGE;
  readonly isListOpen = this.listOpen.asReadonly();
  readonly isCompareOpen = this.compareOpen.asReadonly();
  readonly isBannerRestoreOpen = this.bannerRestoreOpen.asReadonly();

  /**
   * `?version=` names the older version on screen; without it the current one is shown. Called once,
   * from the page's constructor: it loads the version the address names, or the latest again.
   */
  watchAddress(view: Signal<PlanView>, projectId: Signal<string>): void {
    effect(() => {
      const versionId = this.versionId();
      if (view() === 'plan') {
        untracked(() => {
          this.syncWithAddress(projectId(), versionId);
        });
      }
    });
  }

  openList(projectId: string): void {
    this.versions.dismissRestoreError();
    this.listOpen.set(true);
    void this.versions.loadList(projectId);
  }

  closeList(): void {
    this.listOpen.set(false);
  }

  reloadList(projectId: string): void {
    this.versions.dismissRestoreError();
    void this.versions.loadList(projectId);
  }

  compare(projectId: string, choice: CompareChoice): void {
    this.compareOpen.set(true);
    void this.versions.compare(projectId, choice.fromId, choice.toId);
  }

  closeCompare(): void {
    this.compareOpen.set(false);
    this.versions.closeComparison();
  }

  /** View in the versions dialog: the current version is the plan itself. */
  async viewFromList(versionId: string): Promise<void> {
    const version = this.versions.versions().find((entry) => entry.versionId === versionId);
    if (version !== undefined) {
      await this.view(versionId, version.number, version.isCurrent);
    }
  }

  /** Shows an older version read-only; its own row, the current one, takes the user back instead. */
  async view(versionId: string, versionNumber: number, isCurrent: boolean): Promise<void> {
    this.listOpen.set(false);
    if (isCurrent) {
      await this.removeParam();
      this.afterRender(() => {
        this.focusVersionsButton();
      });
      return;
    }
    await this.router.navigate([], {
      relativeTo: this.route,
      queryParams: { [VERSION_PARAM]: versionId, item: null },
      queryParamsHandling: 'merge',
    });
    this.announcer.announce(viewingAnnouncement(versionNumber), 'notice');
  }

  async backToCurrent(): Promise<void> {
    await this.removeParam();
    this.afterRender(() => {
      this.focusVersionsButton();
    });
  }

  openBannerRestore(projectId: string): void {
    this.versions.dismissRestoreError();
    this.bannerRestoreOpen.set(true);
    if (this.versions.versions().length === 0) {
      void this.versions.loadList(projectId);
    }
  }

  closeBannerRestore(): void {
    this.bannerRestoreOpen.set(false);
    this.versions.dismissRestoreError();
  }

  /** Restores; on success every dialog closes, the address drops `version` and focus goes to Versions. */
  async restore(projectId: string, versionId: string): Promise<void> {
    const outcome = await this.versions.restore(projectId, versionId);
    if (outcome !== 'restored') {
      return;
    }
    this.listOpen.set(false);
    this.bannerRestoreOpen.set(false);
    await this.removeParam();
    this.afterRender(() => {
      this.focusVersionsButton();
    });
  }

  /** Reads again what failed: the older version the address names, else the latest. */
  reload(projectId: string): Promise<void> {
    const versionId = this.versionId();
    return versionId === null
      ? this.plan.loadLatest(projectId)
      : this.plan.loadVersion(projectId, versionId);
  }

  private syncWithAddress(projectId: string, versionId: string | null): void {
    const shown = this.plan.plan()?.versionId ?? null;
    if (versionId !== null && versionId !== shown && !this.plan.versionMissing()) {
      // The banner says "version 1 of 3": the list is the one that knows the newest number.
      void this.versions.loadList(projectId);
      void this.plan.loadVersion(projectId, versionId);
    } else if (versionId === null && (this.plan.isReadOnly() || this.plan.versionMissing())) {
      void this.plan.loadLatest(projectId);
    }
  }

  private focusVersionsButton(): void {
    this.host.nativeElement.querySelector<HTMLElement>('[data-versions-button]')?.focus();
  }

  private removeParam(): Promise<boolean> {
    return this.router.navigate([], {
      relativeTo: this.route,
      queryParams: { [VERSION_PARAM]: null, item: null },
      queryParamsHandling: 'merge',
    });
  }

  private afterRender(callback: () => void): void {
    afterNextRender(callback, { injector: this.injector });
  }
}
