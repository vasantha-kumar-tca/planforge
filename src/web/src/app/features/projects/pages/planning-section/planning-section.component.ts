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
import { RouterLink } from '@angular/router';
import { ErrorState } from '../../../../shared/ui/error-state/error-state';
import { LoadingState } from '../../../../shared/ui/loading-state/loading-state';
import { BlueprintReviewComponent } from '../../components/blueprint-review/blueprint-review.component';
import {
  BLUEPRINT_START_ERROR_ID,
  BlueprintSummaryComponent,
} from '../../components/blueprint-summary/blueprint-summary.component';
import {
  PLAN_START_ERROR_ID,
  PlanSummaryComponent,
} from '../../components/plan-summary/plan-summary.component';
import { PlanningRunPanelComponent } from '../../components/planning-run-panel/planning-run-panel.component';
import { PlanningStartPanelComponent } from '../../components/planning-start-panel/planning-start-panel.component';
import { TaskBreakdownComponent } from '../../components/task-breakdown/task-breakdown.component';
import { UtilisationSummaryComponent } from '../../components/utilisation-summary/utilisation-summary.component';
import { BlueprintReviewStore } from '../../data-access/blueprint-review.store';
import {
  PLAN_LOAD_FAILED_HEADING,
  PLAN_LOADING_LABEL,
  PLAN_MISSING_HEADING,
  PLAN_MISSING_MESSAGE,
} from '../../data-access/plan-messages';
import { PlanStore } from '../../data-access/plan.store';
import {
  BLUEPRINT_LOAD_FAILED_HEADING,
  BLUEPRINT_LOADING_LABEL,
  PLANNING_LOAD_FAILED_HEADING,
  PLANNING_LOAD_FAILED_MESSAGE,
  PLANNING_LOADING_LABEL,
} from '../../data-access/planning-messages';
import { PlanningRunStore } from '../../data-access/planning-run.store';
import { type EstimateChangeRequest } from '../../models/plan.model';
import { type ChoiceSwap } from '../../models/planning.model';

type PlanningView = 'loading' | 'failed' | 'empty' | 'run' | 'blueprint' | 'plan';

/**
 * The planning part of the project page: it shows the state of the latest run (none yet, running,
 * failed, waiting for review, approved, plan ready) and wires the stores to the components. The stores
 * belong to the open project, so the live stream stops when the page is left.
 */
@Component({
  selector: 'rm-planning-section',
  imports: [
    BlueprintReviewComponent,
    BlueprintSummaryComponent,
    ErrorState,
    LoadingState,
    PlanningRunPanelComponent,
    PlanningStartPanelComponent,
    PlanSummaryComponent,
    RouterLink,
    TaskBreakdownComponent,
    UtilisationSummaryComponent,
  ],
  providers: [PlanningRunStore, BlueprintReviewStore, PlanStore],
  templateUrl: './planning-section.component.html',
  styleUrl: './planning-section.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class PlanningSectionComponent {
  readonly projectId = input.required<string>();
  readonly hasReadyDocuments = input.required<boolean>();

  protected readonly planning = inject(PlanningRunStore);
  protected readonly blueprint = inject(BlueprintReviewStore);
  protected readonly plan = inject(PlanStore);

  protected readonly startErrorId = PLAN_START_ERROR_ID;
  protected readonly blueprintStartErrorId = BLUEPRINT_START_ERROR_ID;
  protected readonly planLoadingLabel = PLAN_LOADING_LABEL;
  protected readonly planFailedHeading = PLAN_LOAD_FAILED_HEADING;
  protected readonly planMissingHeading = PLAN_MISSING_HEADING;
  protected readonly planMissingMessage = PLAN_MISSING_MESSAGE;
  protected readonly planningLoadingLabel = PLANNING_LOADING_LABEL;
  protected readonly planningFailedHeading = PLANNING_LOAD_FAILED_HEADING;
  protected readonly planningFailedMessage = PLANNING_LOAD_FAILED_MESSAGE;
  protected readonly blueprintLoadingLabel = BLUEPRINT_LOADING_LABEL;
  protected readonly blueprintFailedHeading = BLUEPRINT_LOAD_FAILED_HEADING;

  /** A run the page has seen Running: its approval is one the user just waited for. */
  private readonly watchedRunId = signal<string | null>(null);

  protected readonly view = computed<PlanningView>(() => {
    const run = this.planning.run();
    if (run === null) {
      const status = this.planning.loadStatus();
      if (status === 'failed') {
        return 'failed';
      }
      return status === 'loaded' ? 'empty' : 'loading';
    }
    if (run.status === 'PlanReady') {
      return 'plan';
    }
    return run.status === 'AwaitingBlueprintReview' || run.status === 'BlueprintApproved'
      ? 'blueprint'
      : 'run';
  });
  protected readonly planLoading = computed(
    () =>
      this.view() === 'plan' &&
      this.plan.plan() === null &&
      this.plan.loadStatus() !== 'failed' &&
      this.plan.loadStatus() !== 'notFound',
  );
  /** The run whose arrival at Plan ready the user waited for, once its plan is on screen. */
  private readonly arrivedRunId = computed(() => {
    const run = this.planning.run();
    return run?.status === 'PlanReady' &&
      run.runId === this.watchedRunId() &&
      this.plan.plan() !== null
      ? run.runId
      : null;
  });
  /** The plan is read once per run that reaches Plan ready; edits replace it in the store. */
  private readonly planKey = computed(() => {
    const run = this.planning.run();
    return run?.status === 'PlanReady' ? run.runId : null;
  });
  protected readonly isApproved = computed(
    () => this.planning.run()?.status === 'BlueprintApproved',
  );
  /** Changes whenever there is a different blueprint to read: another run or another status. */
  private readonly blueprintKey = computed(() => {
    const run = this.planning.run();
    return this.view() === 'blueprint' && run !== null ? `${run.runId}|${run.status}` : null;
  });

  private readonly injector = inject(Injector);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly runPanel = viewChild(PlanningRunPanelComponent);
  private readonly planSummary = viewChild(PlanSummaryComponent);
  private readonly blueprintSummary = viewChild(BlueprintSummaryComponent);
  private readonly blueprintReview = viewChild(BlueprintReviewComponent);
  private readonly taskBreakdown = viewChild(TaskBreakdownComponent);
  private readonly errorState = viewChild(ErrorState);
  /** The run whose arrival already got its focus decision, so an edit does not repeat it. */
  private focusedRunId: string | null = null;
  /** Approve ended on a view other than the run panel: its heading takes focus when it renders. */
  private readonly headingFocusPending = signal(false);

  constructor() {
    effect(() => {
      const projectId = this.projectId();
      untracked(() => {
        this.headingFocusPending.set(false);
        void this.planning.loadLatest(projectId);
      });
    });
    effect(() => {
      const run = this.planning.run();
      if (run?.status === 'Running') {
        this.watchedRunId.set(run.runId);
      }
    });
    effect(() => {
      const runId = this.planKey();
      untracked(() => {
        if (runId === null) {
          this.plan.reset();
        } else {
          void this.plan.loadLatest(this.projectId());
        }
      });
    });
    effect(() => {
      const runId = this.arrivedRunId();
      if (runId !== null && runId !== this.focusedRunId) {
        this.focusedRunId = runId;
        untracked(() => {
          afterNextRender(
            () => {
              if (this.focusIsFree()) {
                this.planSummary()?.focusHeading();
              }
            },
            { injector: this.injector },
          );
        });
      }
    });
    effect(() => {
      // No heading owner renders for these views: end the wait rather than hijack focus later.
      const noOwnerView = this.view() === 'run' || this.view() === 'empty';
      if (noOwnerView && this.headingFocusPending()) {
        this.headingFocusPending.set(false);
      } else if (this.shownHeadingOwner() !== undefined && this.headingFocusPending()) {
        afterNextRender(
          () => {
            const owner = this.shownHeadingOwner();
            if (owner !== undefined) {
              this.headingFocusPending.set(false);
              owner.focusHeading();
            }
          },
          { injector: this.injector },
        );
      }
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
  }

  protected async start(): Promise<void> {
    await this.planning.startRun();
    this.focusRunPanelUnless(this.planning.error());
  }

  protected async startNew(): Promise<void> {
    await this.planning.startNewRun();
    // A 409 has shown the active run by now (the store waits for the reload), so the run panel
    // takes focus; any other refusal leaves the view on the plan and focus on the button.
    if (this.planning.error() === null || this.view() === 'run') {
      this.focusRunPanelUnless(null);
    }
  }

  protected async retry(): Promise<void> {
    await this.planning.retry();
    this.focusRunPanelUnless(this.planning.error());
  }

  protected async approve(): Promise<void> {
    await this.blueprint.approve();
    if (this.blueprint.approveError() !== null) {
      return;
    }
    if (this.view() === 'run') {
      this.focusRunPanelUnless(null);
    } else {
      // The run read back as something other than Running: its view renders once its data is
      // read, so the focus waits for that heading.
      this.headingFocusPending.set(true);
    }
  }

  protected addSwap(swap: ChoiceSwap): void {
    this.blueprint.swapChoice(swap);
  }

  protected removeSwap(layer: string): void {
    this.blueprint.undoSwap(layer);
  }

  protected refreshBlueprint(): void {
    void this.blueprint.refresh();
  }

  protected refreshStatus(): void {
    void this.planning.refreshStatus();
  }

  protected reloadPlan(): void {
    void this.plan.loadLatest(this.projectId());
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
          this.focusBackToProjects();
        },
        { injector: this.injector },
      );
    }
  }

  protected reloadPlanning(): void {
    void this.planning.loadLatest(this.projectId());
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

  private shownHeadingOwner(): { focusHeading(): void } | undefined {
    return (
      this.blueprintSummary() ?? this.blueprintReview() ?? this.planSummary() ?? this.errorState()
    );
  }

  private focusBackToProjects(): void {
    this.host.nativeElement.querySelector<HTMLElement>('.alerts a')?.focus();
  }

  /** Focus may move to the plan when it is on the page body or already inside this section. */
  private focusIsFree(): boolean {
    const active = document.activeElement;
    return active === null || active === document.body || this.host.nativeElement.contains(active);
  }

  private focusRunPanelUnless(error: string | null): void {
    if (error !== null) {
      return;
    }
    afterNextRender(() => this.runPanel()?.focusHeading(), { injector: this.injector });
  }
}
