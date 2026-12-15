import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  type ElementRef,
  Injector,
  afterNextRender,
  computed,
  effect,
  inject,
  input,
  signal,
  untracked,
  viewChild,
} from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { Title } from '@angular/platform-browser';
import { NavigationEnd, Router, RouterLink, RouterOutlet } from '@angular/router';
import { filter, map } from 'rxjs';
import { DocumentPreviewStore } from '../../data-access/document-preview.store';
import { DocumentPreviewHostComponent } from '../document-preview-host/document-preview-host.component';
import { ConfirmDialog } from '../../../../shared/ui/confirm-dialog/confirm-dialog';
import { ErrorState } from '../../../../shared/ui/error-state/error-state';
import { LoadingState } from '../../../../shared/ui/loading-state/loading-state';
import { StepNav } from '../../../../shared/ui/step-nav/step-nav';
import { ProjectFormComponent } from '../../components/project-form/project-form.component';
import { ProjectHeaderComponent } from '../../components/project-header/project-header.component';
import { BlueprintReviewStore } from '../../data-access/blueprint-review.store';
import { DocumentAnnouncer } from '../../data-access/document-announcer.store';
import { DocumentIntakeStore } from '../../data-access/document-intake.store';
import { DocumentLiveProgressStore } from '../../data-access/document-live-progress.store';
import { DocumentRowsStore } from '../../data-access/document-rows.store';
import { PlanSelectionStore } from '../../data-access/plan-selection.store';
import { WhatIfStore } from '../../data-access/what-if.store';
import { PlanTreeStore } from '../../data-access/plan-tree.store';
import { PlanCommentaryStore } from '../../data-access/plan-commentary.store';
import { PlanRisksStore } from '../../data-access/plan-risks.store';
import { PlanVersionsStore } from '../../data-access/plan-versions.store';
import { PlanChartViewsStore } from '../../data-access/plan-chart-views.store';
import { PlanStore } from '../../data-access/plan.store';
import { PlanningRunStore } from '../../data-access/planning-run.store';
import { PlanningScopeStore } from '../../data-access/planning-scope.store';
import { ProjectDetailStore } from '../../data-access/project-detail.store';
import { ProjectFormStore } from '../../data-access/project-form.store';
import { UploadLeaveGuard } from '../../data-access/upload-leave-guard.store';
import { type ProjectDraft } from '../../models/project.model';
import { blueprintPhaseOf } from '../../blueprint-phase';
import { PROJECT_TAB_LABELS, activeTabOf } from '../../project-tab';
import { stepNavItemsOf } from '../../project-step-items';
import { currentStepOf, projectStepsOf } from '../../project-steps';
import { PLANNING_STARTED_ANNOUNCEMENT } from '../../data-access/planning-messages';
import { isProjectTabPage } from '../../project-tab-page';
import { ProjectFocus } from '../../project-focus';

function isRead(status: string): boolean {
  return status === 'loaded' || status === 'notFound';
}

/**
 * The frame of one open project (ADR 0035): the header, the step navigation and the room for the tab that
 * the route shows. It loads the project and the latest planning run, owns the title, the edit
 * form and the leave-uploads question, and provides every store of the project, so uploads, live
 * streams and the draft review survive a switch between tabs and end when the project is left.
 */
@Component({
  selector: 'rm-project-frame-page',
  imports: [
    ConfirmDialog,
    DocumentPreviewHostComponent,
    ErrorState,
    LoadingState,
    ProjectFormComponent,
    ProjectHeaderComponent,
    RouterLink,
    RouterOutlet,
    StepNav,
  ],
  providers: [
    DocumentRowsStore,
    DocumentPreviewStore,
    DocumentLiveProgressStore,
    DocumentIntakeStore,
    ProjectDetailStore,
    UploadLeaveGuard,
    ProjectFocus,
    PlanningRunStore,
    PlanningScopeStore,
    BlueprintReviewStore,
    PlanStore,
    PlanChartViewsStore,
    PlanCommentaryStore,
    PlanRisksStore,
    PlanVersionsStore,
    PlanTreeStore,
    PlanSelectionStore,
    WhatIfStore,
  ],
  templateUrl: './project-frame-page.component.html',
  styleUrl: './project-frame-page.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: {
    // Files dropped outside the drop zone are ignored, not opened by the browser.
    '(dragover)': '$event.preventDefault()',
    '(drop)': '$event.preventDefault()',
  },
})
export class ProjectFramePageComponent {
  /** Bound from the route's `:projectId`. */
  readonly projectId = input.required<string>();

  protected readonly store = inject(ProjectDetailStore);
  protected readonly form = inject(ProjectFormStore);
  protected readonly rows = inject(DocumentRowsStore);
  protected readonly planning = inject(PlanningRunStore);
  protected readonly announcer = inject(DocumentAnnouncer);
  protected readonly leaveGuard = inject(UploadLeaveGuard);

  protected readonly isEditing = signal(false);
  /** The API limits load next to the project; until both are in, the page is not ready. */
  private readonly rulesState = signal<'pending' | 'loaded' | 'failed'>('pending');

  /** The project's own load status, except that a project without its limits is not usable. */
  protected readonly viewStatus = computed(() => {
    const status = this.store.loadStatus();
    if (status !== 'loaded') {
      return status;
    }
    const rules = this.rulesState();
    return rules === 'loaded' ? 'loaded' : rules === 'failed' ? 'failed' : 'loading';
  });
  protected readonly isLoading = computed(
    () => this.viewStatus() === 'idle' || this.viewStatus() === 'loading',
  );
  protected readonly loadingLabel = 'Loading the project…';
  /** The one persistent live region: the loading label, then what the announcer says. */
  protected readonly liveAnnouncement = computed(() =>
    this.isLoading() ? this.loadingLabel : this.announcer.message(),
  );

  private readonly router = inject(Router);
  /** The tab the URL shows; null while the bare project address is redirecting. */
  protected readonly activeTab = toSignal(
    this.router.events.pipe(
      filter((event) => event instanceof NavigationEnd),
      map(() => activeTabOf(this.router.url)),
    ),
    { initialValue: activeTabOf(this.router.url) },
  );
  private readonly plan = inject(PlanStore);
  /** A plan exists once the store holds one; the guards read the API for the same fact. */
  private readonly hasPlan = computed(() => this.plan.plan() !== null);
  protected readonly steps = computed(() =>
    stepNavItemsOf(this.projectId(), projectStepsOf(this.planning.run(), this.hasPlan())),
  );
  /**
   * True once the run and the plan were read successfully (or answered "none"). A failed read tells
   * nothing about progress, so no step is treated as locked and the step shows its own error.
   */
  private readonly progressKnown = computed(
    () => isRead(this.planning.loadStatus()) && isRead(this.plan.loadStatus()),
  );

  private readonly title = inject(Title);
  private readonly injector = inject(Injector);
  private readonly focus = inject(ProjectFocus);
  private readonly blueprint = inject(BlueprintReviewStore);
  private readonly commentary = inject(PlanCommentaryStore);
  private readonly risks = inject(PlanRisksStore);
  private readonly versions = inject(PlanVersionsStore);
  private readonly header = viewChild(ProjectHeaderComponent);
  private readonly notFoundHeading = viewChild<ElementRef<HTMLElement>>('notFoundHeading');
  /** Counts tab activations: the first one is the arrival, which focuses the project heading. */
  private activations = 0;

  /**
   * Changes whenever there is a different blueprint to read: another run, or the same run once it
   * is approved. The Blueprint tab shows the draft while it is in review (or applying) and the
   * approved read-only blueprint after that.
   */
  private readonly blueprintKey = computed(() => {
    const run = this.planning.run();
    if (run === null) {
      return null;
    }
    const phase = blueprintPhaseOf(run);
    return phase === null ? null : `${run.runId}|${phase}`;
  });
  /**
   * The plan is read on load and again once per run that reaches Plan ready; edits replace it in
   * the store. A new run does not clear it: the old plan stays readable until the new one is ready.
   */
  private readonly planKey = computed(() => {
    const run = this.planning.run();
    return run?.status === 'PlanReady' ? run.runId : null;
  });

  constructor() {
    this.focus.attach({ header: this.header, notFoundHeading: this.notFoundHeading });
    effect(() => {
      const id = this.projectId();
      untracked(() => {
        void this.loadProject(id);
      });
    });
    effect(() => {
      const project = this.store.project()?.name ?? 'Project';
      const tab = this.activeTab();
      this.title.setTitle(
        tab === null
          ? `${project} · ReqMapper`
          : `${PROJECT_TAB_LABELS[tab]} · ${project} · ReqMapper`,
      );
    });
    effect(() => {
      const key = this.blueprintKey();
      const run = untracked(() => this.planning.run());
      untracked(() => {
        if (key === null || run === null) {
          this.blueprint.reset();
        } else {
          void this.blueprint.load(this.projectId(), run.runId);
        }
      });
    });
    effect(() => {
      const runId = this.planKey();
      untracked(() => {
        if (runId !== null) {
          void this.plan.loadLatest(this.projectId());
        }
      });
    });
    // A step that locks under the reader (Start new run on Blueprint) hands over to the current one.
    effect(() => {
      const tab = this.activeTab();
      const current = this.steps().find((step) => step.link.endsWith(`/${tab ?? ''}`));
      if (tab !== null && current?.state === 'locked' && this.progressKnown()) {
        untracked(() => {
          this.leaveLockedStep();
        });
      }
    });
    // The plan of an approval made on this visit is shown as soon as it is ready, on any tab.
    effect(() => {
      if (this.planning.run()?.status === 'PlanReady' && this.blueprint.approvedHere()) {
        untracked(() => {
          this.blueprint.acknowledgeApprovedHere();
          void this.router.navigate(['/projects', this.projectId(), 'plan']);
        });
      }
    });
    // The announcer outlives this page (it also carries "Created ..." from the list), so empty it.
    inject(DestroyRef).onDestroy(() => {
      this.announcer.clear();
    });
  }

  /** Asked by the route guard; see `UploadLeaveGuard`. */
  canLeave(): boolean | Promise<boolean> {
    return this.leaveGuard.canLeave();
  }

  /** On a switch between tabs focus moves to the new tab's h2 (B5); the arrival focuses the h1. */
  protected tabActivated(page: unknown): void {
    this.activations += 1;
    if (this.activations > 1 && isProjectTabPage(page)) {
      afterNextRender(
        () => {
          page.focusHeading();
        },
        { injector: this.injector },
      );
    }
  }

  protected async retryLoad(): Promise<void> {
    await this.loadProject(this.projectId());
  }

  protected openEditForm(): void {
    this.announcer.clear();
    this.form.clearSaveErrors();
    this.isEditing.set(true);
  }

  protected async saveProject(draft: ProjectDraft): Promise<void> {
    const saved = await this.form.updateProject(this.projectId(), draft);
    if (saved !== null) {
      this.store.applySaved(saved);
      this.closeEditForm();
    }
  }

  /** Cancel, Escape, or Close after "no longer exists" (which reloads to show that state). */
  protected async cancelEditForm(): Promise<void> {
    if (this.form.isProjectGone()) {
      this.isEditing.set(false);
      this.form.clearSaveErrors();
      await this.loadProject(this.projectId());
      return;
    }
    this.closeEditForm();
  }

  protected clearFieldError(key: string): void {
    this.form.clearFieldError(key);
  }

  protected stayOnPage(): void {
    this.leaveGuard.stay();
  }

  protected leavePage(): void {
    this.leaveGuard.leave();
  }

  /**
   * Loads the project, the API limits and the latest run together; the page is ready when the
   * project and the limits arrived. A run that cannot be read leaves the steps without a note and
   * each step shows its own error.
   */
  private async loadProject(projectId: string): Promise<void> {
    this.rulesState.set('pending');
    this.resetPlanStores();
    const [, rulesLoaded] = await Promise.all([
      this.store.load(projectId),
      this.ensureRules(),
      this.planning.loadLatest(projectId),
    ]);
    if (this.planKey() === null) {
      void this.plan.loadLatest(projectId);
    }
    this.rulesState.set(rulesLoaded ? 'loaded' : 'failed');
    this.focus.afterProjectLoaded();
  }

  private leaveLockedStep(): void {
    const target = currentStepOf(this.planning.run(), this.hasPlan());
    if (this.planning.run()?.status === 'Running') {
      this.announcer.announce(PLANNING_STARTED_ANNOUNCEMENT);
    }
    void this.router.navigate(['/projects', this.projectId(), target], { replaceUrl: true });
  }

  /** The list page may have loaded the limits already; then they are not asked for again. */
  private ensureRules(): Promise<boolean> {
    return this.form.rules() === null ? this.form.loadRules() : Promise.resolve(true);
  }

  /** Another project (or a reload) starts from nothing; a new run of this project keeps its plan. */
  private resetPlanStores(): void {
    this.plan.reset();
    this.commentary.reset();
    this.risks.reset();
    this.versions.reset();
  }

  private closeEditForm(): void {
    this.isEditing.set(false);
    this.form.clearSaveErrors();
    this.focus.afterEditClosed();
  }
}
