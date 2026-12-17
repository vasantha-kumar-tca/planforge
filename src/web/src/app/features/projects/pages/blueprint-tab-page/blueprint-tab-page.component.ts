import { ViewDocumentsMenuComponent } from '../view-documents-menu/view-documents-menu.component';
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
  untracked,
  viewChild,
} from '@angular/core';
import { RouterLink } from '@angular/router';
import { ActionBar } from '../../../../shared/ui/action-bar/action-bar';
import { Button } from '../../../../shared/ui/button/button';
import { ErrorState } from '../../../../shared/ui/error-state/error-state';
import { SkeletonRows } from '../../../../shared/ui/skeleton-rows/skeleton-rows';
import { SummaryLine } from '../../../../shared/ui/summary-line/summary-line';
import { nextUniqueId } from '../../../../shared/ui/unique-id';
import { ViewLayout } from '../../../../shared/ui/view-layout/view-layout';
import { ApproveOpenItemsDialogComponent } from '../../components/approve-open-items-dialog/approve-open-items-dialog.component';
import { ArchitectureDiagramComponent } from '../../components/architecture-diagram/architecture-diagram.component';
import { ArchitectureToolingComponent } from '../../components/architecture-tooling/architecture-tooling.component';
import { toolingItemsOf } from '../../components/architecture-tooling/architecture-tooling.model';
import { BlueprintChoiceDialogComponent } from '../../components/blueprint-choice-dialog/blueprint-choice-dialog.component';
import { BlueprintDiscussionDialogComponent } from '../../components/blueprint-discussion-dialog/blueprint-discussion-dialog.component';
import { BlueprintSummaryComponent } from '../../components/blueprint-summary/blueprint-summary.component';
import { BlueprintTableComponent } from '../../components/blueprint-table/blueprint-table.component';
import { PlanningRunPanelComponent } from '../../components/planning-run-panel/planning-run-panel.component';
import { ReviewActionBarComponent } from '../../components/review-action-bar/review-action-bar.component';
import { ExternalToolsSummaryComponent } from '../../components/external-tools-summary/external-tools-summary.component';
import { RunWarningsComponent } from '../../components/run-warnings/run-warnings.component';
import { SwapFlowComponent } from '../../components/swap-flow/swap-flow.component';
import { BlueprintDiscussionStore } from '../../data-access/blueprint-discussion.store';
import { BlueprintPanelStore } from '../../data-access/blueprint-panel.store';
import { BlueprintReviewStore } from '../../data-access/blueprint-review.store';
import {
  BLUEPRINT_LOAD_FAILED_HEADING,
  BLUEPRINT_LOADING_LABEL,
  PLANNING_LOAD_FAILED_HEADING,
  PLANNING_LOAD_FAILED_MESSAGE,
  PLANNING_LOADING_LABEL,
} from '../../data-access/planning-messages';
import { SwapSuggestionsStore } from '../../data-access/swap-suggestions.store';
import { PlanningRunStore } from '../../data-access/planning-run.store';
import { NewRunScopeComponent } from '../new-run-scope/new-run-scope.component';
import { blueprintPhaseOf } from '../../blueprint-phase';
import { blueprintViewOf, type BlueprintView } from '../../blueprint-view';
import { type ChoiceSwap } from '../../models/planning.model';
import { BEST_TECHNOLOGY_NOTE } from '../../planning-scope-line';
import { type ProjectTabPage } from '../../project-tab-page';

const SKELETON_ROWS = 6;

/**
 * The Blueprint step: whatever the latest run offers at the blueprint checkpoint. It shows the
 * run while the plan is built after approval, the table to review, the same table with its controls
 * disabled while the decision is applied and without them after approval, or the failure. It wires the stores to the components
 * and decides what happens when a button is pressed; the API decides what the blueprint is.
 */
@Component({
  selector: 'rm-blueprint-tab-page',
  imports: [
    ArchitectureDiagramComponent,
    ArchitectureToolingComponent,
    ExternalToolsSummaryComponent,
    ActionBar,
    ViewDocumentsMenuComponent,
    ApproveOpenItemsDialogComponent,
    BlueprintChoiceDialogComponent,
    BlueprintDiscussionDialogComponent,
    BlueprintSummaryComponent,
    BlueprintTableComponent,
    Button,
    ErrorState,
    PlanningRunPanelComponent,
    NewRunScopeComponent,
    ReviewActionBarComponent,
    RouterLink,
    RunWarningsComponent,
    SkeletonRows,
    SummaryLine,
    SwapFlowComponent,
    ViewLayout,
  ],
  templateUrl: './blueprint-tab-page.component.html',
  styleUrl: './blueprint-tab-page.component.scss',
  providers: [BlueprintPanelStore, SwapSuggestionsStore, BlueprintDiscussionStore],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class BlueprintTabPageComponent implements ProjectTabPage {
  /** Bound from the frame route's `:projectId`. */
  readonly projectId = input.required<string>();

  protected readonly blueprint = inject(BlueprintReviewStore);
  protected readonly planning = inject(PlanningRunStore);
  protected readonly panel = inject(BlueprintPanelStore);
  protected readonly suggestions = inject(SwapSuggestionsStore);
  protected readonly discussion = inject(BlueprintDiscussionStore);

  protected readonly skeletonRows = SKELETON_ROWS;
  protected readonly planningLoadingLabel = PLANNING_LOADING_LABEL;
  protected readonly blueprintLoadingLabel = BLUEPRINT_LOADING_LABEL;
  protected readonly planningFailedHeading = PLANNING_LOAD_FAILED_HEADING;
  protected readonly planningFailedMessage = PLANNING_LOAD_FAILED_MESSAGE;
  protected readonly blueprintFailedHeading = BLUEPRINT_LOAD_FAILED_HEADING;

  /** The run is applying the decision, or the decision is on its way: the controls are disabled. */
  protected readonly applying = computed(() => {
    const run = this.planning.run();
    return (
      this.blueprint.approving() || (run?.status === 'Running' && run.stage === 'ApplyingDecision')
    );
  });
  /** The tooling choices listed beside the diagram, with any pending swap applied. */
  protected readonly toolingItems = computed(() => {
    const loaded = this.blueprint.blueprint();
    return loaded === null
      ? []
      : toolingItemsOf(loaded.architecture, loaded.choices, this.blueprint.swaps());
  });
  protected readonly bestTechnologyNote = computed(() =>
    this.planning.run()?.scope.mode === 'BestTechnology' ? BEST_TECHNOLOGY_NOTE : null,
  );
  protected readonly isApproved = computed(() => {
    const run = this.planning.run();
    return run !== null && blueprintPhaseOf(run) === 'approved';
  });
  /** An approved run from before task planning: it has no tasks to show, only a new run helps. */
  protected readonly isLegacyApproval = computed(
    () => this.planning.run()?.status === 'BlueprintApproved',
  );
  protected readonly hasPlan = computed(() => {
    const status = this.planning.run()?.status;
    return status === 'PlanReady' || status === 'Completed';
  });
  /** The id the open row's button names in `aria-controls`, now the details dialog. */
  protected readonly detailsDialogId = nextUniqueId('rm-blueprint-dialog');
  protected readonly busyLabel = computed(() =>
    this.planning.run()?.stage === 'ApplyingDecision' ? 'Applying…' : 'Approving…',
  );

  protected readonly view = computed<BlueprintView>(() =>
    blueprintViewOf({
      run: this.planning.run(),
      runLoadFailed: this.planning.loadStatus() === 'failed',
      blueprintLoadFailed: this.blueprint.loadStatus() === 'failed',
      hasBlueprint: this.blueprint.blueprint() !== null,
    }),
  );
  protected readonly failedIsBlueprint = computed(
    () => this.planning.run() !== null && this.blueprint.loadStatus() === 'failed',
  );

  /** The one error that must stay visible above the table: a refused action or approval. */
  protected readonly actionError = computed(() =>
    this.view() === 'blueprint' ? (this.blueprint.approveError() ?? this.planning.error()) : null,
  );

  private readonly injector = inject(Injector);
  private readonly heading = viewChild<ElementRef<HTMLElement>>('heading');
  private readonly applyingNote = viewChild<ElementRef<HTMLElement>>('applyingNote');
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly table = viewChild(BlueprintTableComponent);
  private readonly runPanel = viewChild(PlanningRunPanelComponent);
  private readonly reviewBar = viewChild(ReviewActionBarComponent);
  /** The user watched the run: it stays set through the loading of the blueprint that follows. */
  private watchedTheRun = false;
  private wasApplying = false;

  constructor() {
    effect(() => {
      const view = this.view();
      untracked(() => {
        this.focusHeadingWhenReviewIsReady(view);
      });
    });
    effect(() => {
      const applying = this.applying();
      untracked(() => {
        this.moveFocusFromNoteWhenApplied(applying);
        this.wasApplying = applying;
      });
    });
  }

  focusHeading(): void {
    this.heading()?.nativeElement.focus();
  }

  protected selectLayer(layer: string): void {
    this.panel.select(layer);
  }

  protected closePanel(): void {
    const layer = this.panel.selectedLayer();
    this.panel.close();
    this.focusTechnology(layer);
  }

  protected startSwap(layer: string): void {
    this.suggestions.start(this.projectId(), layer);
    this.panel.startSwap(layer);
  }

  protected swapMade(swap: ChoiceSwap): void {
    this.blueprint.swapChoice(swap);
    this.suggestions.reset();
    this.panel.endSwap();
    this.focusTechnology(swap.layer);
  }

  protected cancelSwap(): void {
    const layer = this.panel.swappingLayer();
    this.suggestions.reset();
    this.panel.endSwap();
    this.focusTechnology(layer);
  }

  protected undoSwap(layer: string): void {
    this.blueprint.undoSwap(layer);
    this.focusTechnology(layer);
  }

  protected approve(): void {
    const { gaps, unreviewed, swaps } = this.blueprint.openItems();
    if (gaps.length + unreviewed.length + swaps.length === 0) {
      void this.submitApproval();
    } else {
      this.panel.askApproval();
    }
  }

  protected approveAnyway(): void {
    this.panel.dismissApproval();
    void this.submitApproval();
  }

  /**
   * Back to the review: the first gap, else the first row not marked as reviewed, opens. With only
   * swaps open there is no row to open, so focus goes to Approve.
   */
  protected keepReviewing(): void {
    this.panel.dismissApproval();
    const { gaps, unreviewed } = this.blueprint.openItems();
    const target = gaps.at(0) ?? unreviewed.at(0);
    if (target === undefined) {
      this.focusApprove();
      return;
    }
    this.panel.select(target.layer);
  }

  protected cancelApproval(): void {
    this.panel.dismissApproval();
    this.focusApprove();
  }

  /** Retry on the failed view: the blueprint when that is what failed, else the run. */
  protected retryFailed(): void {
    if (this.failedIsBlueprint()) {
      void this.blueprint.refresh();
    } else {
      void this.planning.loadLatest(this.projectId());
    }
  }

  protected async retryRun(): Promise<void> {
    await this.planning.retry();
    this.focusRunPanelUnless(this.planning.error() !== null);
  }

  protected afterNewRunStarted(): void {
    // A 409 has shown the active run by now, so the run panel takes focus; any other refusal keeps the view.
    const refused = this.planning.error() !== null && this.view() !== 'run';
    this.focusRunPanelUnless(refused);
  }

  private async submitApproval(): Promise<void> {
    await this.blueprint.approve();
    if (this.blueprint.approveError() !== null) {
      this.focusApprove();
      return;
    }
    this.discussion.reset();
    // The Approve button is now busy and cannot keep focus, so the note takes it.
    this.afterRender(() => {
      this.applyingNote()?.nativeElement.focus();
    });
  }

  private focusApprove(): void {
    this.afterRender(() => {
      this.reviewBar()?.focusApprove();
    });
  }

  /** Puts focus on a layer's technology button once the row has been drawn again. */
  private focusTechnology(layer: string | null): void {
    if (layer === null) {
      return;
    }
    this.afterRender(() => {
      this.table()?.focusTechnology(layer);
    });
  }

  private focusRunPanelUnless(refused: boolean): void {
    if (refused) {
      return;
    }
    this.afterRender(() => {
      this.runPanel()?.focusHeading();
    });
  }

  /**
   * The run reached the checkpoint while the user watched it: the heading takes focus. The view
   * goes from the run through loading to the blueprint, so the flag outlasts the run view.
   */
  private focusHeadingWhenReviewIsReady(view: BlueprintView): void {
    if (view === 'loading') {
      return;
    }
    const watched = this.watchedTheRun;
    this.watchedTheRun = view === 'run';
    if (!watched || view !== 'blueprint') {
      return;
    }
    this.afterRender(() => {
      if (this.focusIsFree()) {
        this.focusHeading();
      }
    });
  }

  /** The decision was applied: if focus is still on the "Applying" note, it moves to the heading. */
  private moveFocusFromNoteWhenApplied(applying: boolean): void {
    const note = this.applyingNote()?.nativeElement;
    if (this.wasApplying && !applying && note !== undefined && note === document.activeElement) {
      this.afterRender(() => {
        this.focusHeading();
      });
    }
  }

  /** Runs once the view has been drawn again, so focus can go to what was just shown. */
  private afterRender(action: () => void): void {
    afterNextRender(action, { injector: this.injector });
  }

  /** Focus may move when it is on the page body or already inside this tab. */
  private focusIsFree(): boolean {
    const active = document.activeElement;
    return active === null || active === document.body || this.host.nativeElement.contains(active);
  }
}
