import {
  ChangeDetectionStrategy,
  Component,
  type ElementRef,
  Injector,
  afterNextRender,
  computed,
  inject,
  input,
  viewChild,
} from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { EmptyState } from '../../../../shared/ui/empty-state/empty-state';
import { ErrorState } from '../../../../shared/ui/error-state/error-state';
import { LoadingState } from '../../../../shared/ui/loading-state/loading-state';
import { SummaryLine } from '../../../../shared/ui/summary-line/summary-line';
import { ViewLayout } from '../../../../shared/ui/view-layout/view-layout';
import {
  PLAN_START_ERROR_ID,
  PlanSummaryComponent,
} from '../../components/plan-summary/plan-summary.component';
import { TaskBreakdownComponent } from '../../components/task-breakdown/task-breakdown.component';
import { UtilisationSummaryComponent } from '../../components/utilisation-summary/utilisation-summary.component';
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
import { type ProjectTabPage } from '../../project-tab-page';

type PlanView = 'loading' | 'none' | 'failed' | 'missing' | 'plan';

/**
 * The Plan tab. For now it keeps the plan screen as it was before the redesign, moved here from
 * the project page; the redesigned tab follows (docs/plans/ux-redesign.md, step 14). The frame
 * loads the plan once the latest run is Plan ready; this page shows it and handles estimate edits.
 */
@Component({
  selector: 'rm-plan-tab-page',
  imports: [
    EmptyState,
    ErrorState,
    LoadingState,
    PlanSummaryComponent,
    RouterLink,
    SummaryLine,
    TaskBreakdownComponent,
    UtilisationSummaryComponent,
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

  protected readonly startErrorId = PLAN_START_ERROR_ID;
  protected readonly loadingLabel = PLAN_LOADING_LABEL;
  protected readonly failedHeading = PLAN_LOAD_FAILED_HEADING;
  protected readonly failedMessage = PLANNING_LOAD_FAILED_MESSAGE;
  protected readonly missingHeading = PLAN_MISSING_HEADING;
  protected readonly missingMessage = PLAN_MISSING_MESSAGE;

  protected readonly view = computed<PlanView>(() => {
    if (this.planning.loadStatus() === 'failed') {
      return 'failed';
    }
    const run = this.planning.run();
    if (run === null) {
      return this.planning.loadStatus() === 'loaded' ? 'none' : 'loading';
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

  private readonly injector = inject(Injector);
  private readonly router = inject(Router);
  private readonly heading = viewChild<ElementRef<HTMLElement>>('heading');
  private readonly planSummary = viewChild(PlanSummaryComponent);
  private readonly taskBreakdown = viewChild(TaskBreakdownComponent);
  private readonly errorState = viewChild(ErrorState);
  private readonly alerts = viewChild<ElementRef<HTMLElement>>('alerts');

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

  protected async saveEstimate(change: EstimateChangeRequest): Promise<void> {
    this.planning.dismissError();
    const outcome = await this.plan.changeEstimate(change.taskId, change.estimatedHours);
    if (outcome === 'saved') {
      this.taskBreakdown()?.focusEditButton(change.taskId);
    } else if (outcome === 'invalid') {
      this.taskBreakdown()?.focusHoursField();
    } else if (outcome === 'reloaded') {
      afterNextRender(
        () => {
          this.focusAfterReload();
        },
        { injector: this.injector },
      );
    } else if (outcome === 'gone') {
      afterNextRender(
        () => {
          this.alerts()?.nativeElement.querySelector<HTMLElement>('a')?.focus();
        },
        { injector: this.injector },
      );
    }
  }

  /** The reloaded plan's heading, or the error state when the reload failed or found no plan. */
  private focusAfterReload(): void {
    const status = this.plan.loadStatus();
    if (status === 'failed' || status === 'notFound') {
      this.errorState()?.focusHeading();
    } else {
      this.planSummary()?.focusHeading();
    }
  }
}
