import {
  ChangeDetectionStrategy,
  Component,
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
import { ErrorState } from '../../../../shared/ui/error-state/error-state';
import { LoadingState } from '../../../../shared/ui/loading-state/loading-state';
import { BlueprintReviewComponent } from '../../components/blueprint-review/blueprint-review.component';
import { BlueprintSummaryComponent } from '../../components/blueprint-summary/blueprint-summary.component';
import { PlanningRunPanelComponent } from '../../components/planning-run-panel/planning-run-panel.component';
import { PlanningStartPanelComponent } from '../../components/planning-start-panel/planning-start-panel.component';
import { BlueprintReviewStore } from '../../data-access/blueprint-review.store';
import {
  BLUEPRINT_LOAD_FAILED_HEADING,
  BLUEPRINT_LOADING_LABEL,
  PLANNING_LOAD_FAILED_HEADING,
  PLANNING_LOAD_FAILED_MESSAGE,
  PLANNING_LOADING_LABEL,
} from '../../data-access/planning-messages';
import { PlanningRunStore } from '../../data-access/planning-run.store';
import { type ChoiceSwap } from '../../models/planning.model';

type PlanningView = 'loading' | 'failed' | 'empty' | 'run' | 'blueprint';

/**
 * The planning part of the project page: it shows the state of the latest run (none yet, running,
 * failed, waiting for review, approved) and wires the two stores to the components. The stores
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
  ],
  providers: [PlanningRunStore, BlueprintReviewStore],
  templateUrl: './planning-section.component.html',
  styleUrl: './planning-section.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class PlanningSectionComponent {
  readonly projectId = input.required<string>();
  readonly hasReadyDocuments = input.required<boolean>();

  protected readonly planning = inject(PlanningRunStore);
  protected readonly blueprint = inject(BlueprintReviewStore);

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
    return run.status === 'AwaitingBlueprintReview' || run.status === 'BlueprintApproved'
      ? 'blueprint'
      : 'run';
  });
  protected readonly isApproved = computed(
    () => this.planning.run()?.status === 'BlueprintApproved',
  );
  protected readonly takeFocus = computed(() => {
    const run = this.planning.run();
    return run?.status === 'BlueprintApproved' && run.runId === this.watchedRunId();
  });
  /** Changes whenever there is a different blueprint to read: another run or another status. */
  private readonly blueprintKey = computed(() => {
    const run = this.planning.run();
    return this.view() === 'blueprint' && run !== null ? `${run.runId}|${run.status}` : null;
  });

  private readonly injector = inject(Injector);
  private readonly runPanel = viewChild(PlanningRunPanelComponent);

  constructor() {
    effect(() => {
      const projectId = this.projectId();
      untracked(() => {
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
    this.focusRunPanelUnless(this.planning.error());
  }

  protected async retry(): Promise<void> {
    await this.planning.retry();
    this.focusRunPanelUnless(this.planning.error());
  }

  protected async approve(): Promise<void> {
    await this.blueprint.approve();
    this.focusRunPanelUnless(this.blueprint.approveError());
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

  protected reloadPlanning(): void {
    void this.planning.loadLatest(this.projectId());
  }

  private focusRunPanelUnless(error: string | null): void {
    if (error !== null) {
      return;
    }
    afterNextRender(() => this.runPanel()?.focusHeading(), { injector: this.injector });
  }
}
