import {
  ChangeDetectionStrategy,
  Component,
  ElementRef,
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
import { Router, RouterLink } from '@angular/router';
import { ActionBar } from '../../../../shared/ui/action-bar/action-bar';
import { Button } from '../../../../shared/ui/button/button';
import { DetailsPanel } from '../../../../shared/ui/details-panel/details-panel';
import { EmptyState } from '../../../../shared/ui/empty-state/empty-state';
import { ErrorState } from '../../../../shared/ui/error-state/error-state';
import { SkeletonRows } from '../../../../shared/ui/skeleton-rows/skeleton-rows';
import { SummaryLine } from '../../../../shared/ui/summary-line/summary-line';
import { nextUniqueId } from '../../../../shared/ui/unique-id';
import { ViewLayout } from '../../../../shared/ui/view-layout/view-layout';
import { PlanningRunPanelComponent } from '../../components/planning-run-panel/planning-run-panel.component';
import { PeopleTableComponent } from '../../components/people-table/people-table.component';
import { PlanSummaryComponent } from '../../components/plan-summary/plan-summary.component';
import { TaskDetailsComponent } from '../../components/task-details/task-details.component';
import { TaskTableComponent } from '../../components/task-table/task-table.component';
import { toTaskRows } from '../../components/task-table/task-row-view';
import {
  PLAN_LOAD_FAILED_HEADING,
  PLAN_LOADING_LABEL,
  PLAN_MISSING_HEADING,
  PLAN_MISSING_MESSAGE,
} from '../../data-access/plan-messages';
import { PlanStore } from '../../data-access/plan.store';
import { PLANNING_LOAD_FAILED_MESSAGE } from '../../data-access/planning-messages';
import { PlanningRunStore } from '../../data-access/planning-run.store';
import { type EstimateChangeRequest } from '../../models/plan.model';
import { isPlanInProgress } from '../../plan-progress';
import { type ProjectTabPage } from '../../project-tab-page';

type PlanView = 'loading' | 'none' | 'run' | 'failed' | 'missing' | 'plan';

const SKELETON_ROWS = 6;

/**
 * The Plan tab. The frame loads the plan once the latest run is Plan ready; this page shows it
 * (summary, task table with its details panel, people) and handles estimate edits and a new run.
 * After the blueprint is approved and until the plan is ready it shows the live run instead.
 * The API decides every number; the page wires the stores to the components and moves focus.
 */
@Component({
  selector: 'rm-plan-tab-page',
  imports: [
    ActionBar,
    Button,
    DetailsPanel,
    EmptyState,
    ErrorState,
    PeopleTableComponent,
    PlanSummaryComponent,
    PlanningRunPanelComponent,
    RouterLink,
    SkeletonRows,
    SummaryLine,
    TaskDetailsComponent,
    TaskTableComponent,
    ViewLayout,
  ],
  templateUrl: './plan-tab-page.component.html',
  styleUrl: './plan-tab-page.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class PlanTabPageComponent implements ProjectTabPage {
  /** Bound from the frame route's `:projectId`. */
  readonly projectId = input.required<string>();

  protected readonly planning = inject(PlanningRunStore);
  protected readonly plan = inject(PlanStore);

  protected readonly skeletonRows = SKELETON_ROWS;
  protected readonly loadingLabel = PLAN_LOADING_LABEL;
  protected readonly failedHeading = PLAN_LOAD_FAILED_HEADING;
  protected readonly failedMessage = PLANNING_LOAD_FAILED_MESSAGE;
  protected readonly missingHeading = PLAN_MISSING_HEADING;
  protected readonly missingMessage = PLAN_MISSING_MESSAGE;
  protected readonly detailsPanelId = nextUniqueId('rm-details-panel');

  protected readonly view = computed<PlanView>(() => {
    if (this.planning.loadStatus() === 'failed') {
      return 'failed';
    }
    const run = this.planning.run();
    if (run === null) {
      return this.planning.loadStatus() === 'loaded' ? 'none' : 'loading';
    }
    if (isPlanInProgress(run)) {
      return 'run';
    }
    if (run.status !== 'PlanReady') {
      return 'none';
    }
    const status = this.plan.loadStatus();
    if (status === 'failed') {
      return 'failed';
    }
    if (status === 'notFound') {
      return 'missing';
    }
    return this.plan.plan() === null ? 'loading' : 'plan';
  });

  /** The task whose details are open. */
  protected readonly selectedTaskId = signal<string | null>(null);
  /** The open task as the table shows it; null once the plan no longer has it. */
  protected readonly selectedTask = computed(() => {
    const selected = this.selectedTaskId();
    const tasks = this.plan.plan()?.tasks ?? [];
    return toTaskRows(tasks).find((row) => row.taskId === selected) ?? null;
  });
  protected readonly showsAlert = computed(
    () => this.view() === 'plan' && (this.plan.alert() !== null || this.planning.error() !== null),
  );
  protected readonly offersProjects = computed(
    () => this.plan.alert()?.backToProjects === true || this.planning.projectGone(),
  );

  private readonly injector = inject(Injector);
  private readonly router = inject(Router);
  private readonly heading = viewChild<ElementRef<HTMLElement>>('heading');
  private readonly table = viewChild(TaskTableComponent);
  private readonly details = viewChild(TaskDetailsComponent);
  private readonly errorState = viewChild(ErrorState);
  private readonly alerts = viewChild<ElementRef<HTMLElement>>('alerts');
  private readonly runPanel = viewChild(PlanningRunPanelComponent);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  /** The user watched the run: it stays set through the loading of the plan that follows. */
  private watchedTheRun = false;

  constructor() {
    effect(() => {
      const view = this.view();
      untracked(() => {
        this.focusHeadingWhenPlanArrives(view);
      });
    });
  }

  focusHeading(): void {
    this.heading()?.nativeElement.focus();
  }

  /** Reads again what failed: the run when that could not be read, otherwise the plan. */
  protected retryLoad(): void {
    if (this.planning.loadStatus() === 'failed') {
      void this.planning.loadLatest(this.projectId());
    } else {
      void this.plan.loadLatest(this.projectId());
    }
  }

  protected async retryRun(): Promise<void> {
    await this.planning.retry();
    if (this.planning.error() === null) {
      this.afterRender(() => {
        this.runPanel()?.focusHeading();
      });
    }
  }

  protected refreshStatus(): void {
    void this.planning.refreshStatus();
  }

  /** The new run is followed on the Blueprint tab, which shows every run that is not a plan. */
  protected async startNew(): Promise<void> {
    await this.planning.startNewRun();
    if (this.planning.error() === null || this.planning.run()?.status !== 'PlanReady') {
      await this.router.navigate(['/projects', this.projectId(), 'blueprint']);
    }
  }

  protected selectTask(taskId: string): void {
    this.selectedTaskId.set(taskId);
    this.afterRender(() => {
      this.details()?.focusHeading();
    });
  }

  protected closePanel(): void {
    const taskId = this.selectedTaskId();
    this.selectedTaskId.set(null);
    if (taskId !== null) {
      this.afterRender(() => {
        this.table()?.focusTask(taskId);
      });
    }
  }

  /** The editor opens in the table, so the panel closes first. */
  protected editSelected(taskId: string): void {
    this.selectedTaskId.set(null);
    this.plan.startEdit(taskId);
  }

  protected async saveEstimate(change: EstimateChangeRequest): Promise<void> {
    this.planning.dismissError();
    const outcome = await this.plan.changeEstimate(change.taskId, change.estimatedHours);
    if (outcome === 'saved') {
      this.table()?.focusEditButton(change.taskId);
    } else if (outcome === 'invalid') {
      this.table()?.focusHoursField();
    } else if (outcome === 'reloaded') {
      this.afterRender(() => {
        this.focusAfterReload();
      });
    } else if (outcome === 'gone') {
      this.afterRender(() => {
        this.alerts()?.nativeElement.querySelector<HTMLElement>('a')?.focus();
      });
    }
  }

  /** The page heading, or the error state when the reload failed or found no plan. */
  private focusAfterReload(): void {
    const status = this.plan.loadStatus();
    if (status === 'failed' || status === 'notFound') {
      this.errorState()?.focusHeading();
    } else {
      this.focusHeading();
    }
  }

  /**
   * The plan arrived while the user watched the run: the heading takes focus, unless the user has
   * moved on. The view goes from the run through loading to the plan, so the flag outlasts loading.
   */
  private focusHeadingWhenPlanArrives(view: PlanView): void {
    if (view === 'loading') {
      return;
    }
    const watched = this.watchedTheRun;
    this.watchedTheRun = view === 'run';
    if (watched && view === 'plan') {
      this.afterRender(() => {
        const active = document.activeElement;
        if (
          active === null ||
          active === document.body ||
          this.host.nativeElement.contains(active)
        ) {
          this.focusHeading();
        }
      });
    }
  }

  private afterRender(callback: () => void): void {
    afterNextRender(callback, { injector: this.injector });
  }
}
