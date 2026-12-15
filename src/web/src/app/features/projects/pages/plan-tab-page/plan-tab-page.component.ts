import {
  ChangeDetectionStrategy,
  Component,
  ElementRef,
  computed,
  effect,
  inject,
  input,
  untracked,
  viewChild,
  viewChildren,
} from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { ActionBar } from '../../../../shared/ui/action-bar/action-bar';
import { Button } from '../../../../shared/ui/button/button';
import { Icon } from '../../../../shared/ui/icon/icon';
import { DetailsPanel } from '../../../../shared/ui/details-panel/details-panel';
import { EmptyState } from '../../../../shared/ui/empty-state/empty-state';
import { OverflowMenu } from '../../../../shared/ui/overflow-menu/overflow-menu';
import { ConfirmDialog } from '../../../../shared/ui/confirm-dialog/confirm-dialog';
import { ErrorState } from '../../../../shared/ui/error-state/error-state';
import { SkeletonRows } from '../../../../shared/ui/skeleton-rows/skeleton-rows';
import { SegmentedControl } from '../../../../shared/ui/segmented-control/segmented-control';
import { MEDIUM_AND_UP_QUERY, matchesMedia } from '../../../../shared/ui/media-query';
import { ViewLayout } from '../../../../shared/ui/view-layout/view-layout';
import { AllocationCommentaryComponent } from '../../components/allocation-commentary/allocation-commentary.component';
import { RiskFindingsListComponent } from '../../components/risk-findings-list/risk-findings-list.component';
import { PinMemberDialogComponent } from '../../components/pin-member-dialog/pin-member-dialog.component';
import { PlanChartsComponent } from '../../components/plan-charts/plan-charts.component';
import { PlanFilterBarComponent } from '../../components/plan-filter-bar/plan-filter-bar.component';
import { PlanTreeComponent } from '../../components/plan-tree/plan-tree.component';
import { PlanTreeToolbarComponent } from '../../components/plan-tree-toolbar/plan-tree-toolbar.component';
import { PlanNodeDialogComponent } from '../../components/plan-node-dialog/plan-node-dialog.component';
import { PeopleTableComponent } from '../../components/people-table/people-table.component';
import { PlanVersionComparisonComponent } from '../../components/plan-version-comparison/plan-version-comparison.component';
import { WhatIfDialogComponent } from '../../components/what-if-dialog/what-if-dialog.component';
import { PlanVersionsDialogComponent } from '../../components/plan-versions-dialog/plan-versions-dialog.component';
import { ReadOnlyVersionBannerComponent } from '../../components/read-only-version-banner/read-only-version-banner.component';
import { PlanSummaryComponent } from '../../components/plan-summary/plan-summary.component';
import { ExternalToolsSummaryComponent } from '../../components/external-tools-summary/external-tools-summary.component';
import { RunWarningsComponent } from '../../components/run-warnings/run-warnings.component';
import {
  PLAN_EDITABLE_AGAIN_ANNOUNCEMENT,
  PLAN_PAGE_MESSAGES,
  PLAN_READ_ONLY_NOTE_ID,
  PLAN_READ_ONLY_NOTE,
} from '../../data-access/plan-messages';
import { PlanVersionsStore } from '../../data-access/plan-versions.store';
import { WhatIfStore } from '../../data-access/what-if.store';
import { PlanChartViewsStore } from '../../data-access/plan-chart-views.store';
import { PlanSelectionStore } from '../../data-access/plan-selection.store';
import { filterQueryOf, writeFilterToUrl } from '../../data-access/plan-filter-query';
import { PlanTreeStore } from '../../data-access/plan-tree.store';
import { PlanRisksStore } from '../../data-access/plan-risks.store';
import { PlanCommentaryStore } from '../../data-access/plan-commentary.store';
import { PlanStore } from '../../data-access/plan.store';
import { PlanningRunStore } from '../../data-access/planning-run.store';
import { NewRunScopeComponent } from '../new-run-scope/new-run-scope.component';
import { type EstimateChangeRequest, type PlanFilterQuery } from '../../models/plan.model';
import { PLAN_LAYOUT_OPTIONS, type PlanView, planViewOf, layoutOf } from '../../plan-page-view';
import { type ProjectTabPage } from '../../project-tab-page';
import { DocumentAnnouncer } from '../../data-access/document-announcer.store';
import { DeckExportFlow } from './deck-export-flow';
import { PlanNodeDialogFlow } from './plan-node-dialog-flow';
import { PlanPageFocus } from './plan-page-focus';
import { PlanPinFlow } from './plan-pin-flow';
import { PlanRisksFlow } from './plan-risks-flow';
import { PlanSuggestionsFlow } from './plan-suggestions-flow';
import { PlanVersionsFlow } from './plan-versions-flow';
import { WhatIfFlow } from './what-if-flow';

const SKELETON_ROWS = 6;

/**
 * The Plan step. The frame loads the plan; this page shows it (summary, filters, tree, people) and
 * handles estimate edits and a new run. While a newer run is running the plan stays readable but
 * cannot be edited (the API refuses with 409 `Plans.RunInProgress`). The API decides every number;
 * the page wires stores to components and moves focus.
 */
@Component({
  selector: 'rm-plan-tab-page',
  imports: [
    ExternalToolsSummaryComponent,
    ActionBar,
    AllocationCommentaryComponent,
    Button,
    ConfirmDialog,
    DetailsPanel,
    EmptyState,
    ErrorState,
    Icon,
    OverflowMenu,
    PeopleTableComponent,
    PinMemberDialogComponent,
    PlanChartsComponent,
    PlanFilterBarComponent,
    PlanNodeDialogComponent,
    PlanSummaryComponent,
    PlanTreeComponent,
    PlanTreeToolbarComponent,
    PlanVersionComparisonComponent,
    PlanVersionsDialogComponent,
    WhatIfDialogComponent,
    NewRunScopeComponent,
    ReadOnlyVersionBannerComponent,
    RiskFindingsListComponent,
    RouterLink,
    RunWarningsComponent,
    SegmentedControl,
    SkeletonRows,
    ViewLayout,
  ],
  templateUrl: './plan-tab-page.component.html',
  styleUrl: './plan-tab-page.component.scss',
  providers: [
    DeckExportFlow,
    PlanPageFocus,
    PlanPinFlow,
    PlanNodeDialogFlow,
    PlanRisksFlow,
    PlanSuggestionsFlow,
    PlanVersionsFlow,
    WhatIfFlow,
  ],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class PlanTabPageComponent implements ProjectTabPage {
  /** Bound from the frame route's `:projectId`. */
  readonly projectId = input.required<string>();

  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);
  protected readonly planning = inject(PlanningRunStore);
  protected readonly plan = inject(PlanStore);
  protected readonly commentary = inject(PlanCommentaryStore);
  protected readonly risks = inject(PlanRisksStore);
  protected readonly chartViews = inject(PlanChartViewsStore);
  protected readonly versions = inject(PlanVersionsStore);
  protected readonly versionFlow = inject(PlanVersionsFlow);
  protected readonly whatIf = inject(WhatIfStore);
  protected readonly whatIfFlow = inject(WhatIfFlow);
  protected readonly suggestionsFlow = inject(PlanSuggestionsFlow);
  protected readonly pinFlow = inject(PlanPinFlow);
  protected readonly nodeFlow = inject(PlanNodeDialogFlow);
  protected readonly riskFlow = inject(PlanRisksFlow);
  protected readonly deckExport = inject(DeckExportFlow);
  protected readonly announcer = inject(DocumentAnnouncer);
  private readonly focus = inject(PlanPageFocus);
  protected readonly tree = inject(PlanTreeStore);

  protected readonly skeletonRows = SKELETON_ROWS;
  protected readonly messages = PLAN_PAGE_MESSAGES;
  protected readonly viewOptions = PLAN_LAYOUT_OPTIONS;
  /** Below 600px the summary drops the epic and story counts. */
  protected readonly isMediumOrWider = matchesMedia(MEDIUM_AND_UP_QUERY);

  private readonly queryParams = toSignal(this.route.queryParamMap, {
    initialValue: this.route.snapshot.queryParamMap,
  });
  /** Breakdown or Charts, from `?view=charts` in the address. */
  protected readonly layout = computed(() => layoutOf(this.queryParams().get('view')));

  protected readonly view = computed<PlanView>(() =>
    planViewOf({
      planLoadStatus: this.plan.loadStatus(),
      plan: this.plan.plan(),
    }),
  );

  /** A newer run is running: the plan below is the old one and is read-only until the run ends. */
  protected readonly runInProgress = computed(() => this.planning.run()?.status === 'Running');
  protected readonly readOnlyNote = PLAN_READ_ONLY_NOTE;
  protected readonly noteId = PLAN_READ_ONLY_NOTE_ID;
  protected readonly describedByNote = computed(() => (this.runInProgress() ? this.noteId : null));
  /** The older plan version is shown, or a newer run is running. */
  protected readonly cannotEdit = computed(() => this.plan.isReadOnly() || this.runInProgress());

  protected readonly selected = inject(PlanSelectionStore);
  protected readonly hasNoTasks = computed(() => (this.plan.plan()?.totals.taskCount ?? 0) === 0);
  protected readonly matchesNothing = computed(
    () => this.plan.isFiltered() && this.tree.rows().length === 0,
  );
  protected readonly showsAlert = computed(
    () =>
      this.view() === 'plan' &&
      (this.plan.alert() !== null ||
        this.planning.error() !== null ||
        this.nodeFlow.notice() !== null ||
        this.deckExport.error() !== null),
  );
  protected readonly suggestionsExpanded = computed(() =>
    this.commentary.isSuggestionsExpanded(this.projectId()),
  );
  protected readonly risksExpanded = computed(() => this.risks.isExpanded(this.projectId()));
  /** The titles of the plan's tasks: a bottleneck names its dependants by ID only. */
  protected readonly riskTaskTitles = computed<ReadonlyMap<string, string>>(
    () => new Map([...this.plan.tasksById()].map(([taskId, task]) => [taskId, task.title])),
  );
  protected readonly showsCommentary = computed(
    () => this.view() === 'plan' && !this.hasNoTasks() && !this.plan.versionMissing(),
  );
  protected readonly offersProjects = computed(
    () => this.plan.alert()?.backToProjects === true || this.planning.projectGone(),
  );

  private readonly heading = viewChild<ElementRef<HTMLElement>>('heading');
  private readonly treeGrid = viewChild(PlanTreeComponent);
  private readonly commentaryRegions = viewChildren(AllocationCommentaryComponent);
  private readonly riskRegions = viewChildren(RiskFindingsListComponent);
  private readonly filterBar = viewChild(PlanFilterBarComponent);
  private readonly errorState = viewChild(ErrorState);
  private readonly alerts = viewChild<ElementRef<HTMLElement>>('alerts');
  private readonly nodeDialog = viewChild(PlanNodeDialogComponent);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  private restoredFilters = false;
  /** Whether the run was running when last looked at; a change from true to false is announced. */
  private wasRunInProgress = false;

  constructor() {
    this.focus.attach({
      tree: this.treeGrid,
      errorState: this.errorState,
      commentary: () => this.commentaryRegions().at(-1),
      risks: () => this.riskRegions().at(-1),
      alertLink: () => this.alerts()?.nativeElement.querySelector<HTMLElement>('a') ?? undefined,
      nodeDialog: this.nodeDialog,
      heading: () => this.heading()?.nativeElement,
      host: () => this.host.nativeElement,
    });
    effect(() => {
      const view = this.view();
      untracked(() => {
        this.restoreFiltersFromUrl(view);
      });
    });
    // A write the API refused because a run is running: read the run, so the page shows the note.
    effect(() => {
      if (this.plan.alert()?.runInProgress === true) {
        untracked(() => {
          void this.planning.loadLatest(this.projectId());
        });
      }
    });
    // The run ended while the reader is here: say that editing works again (not on first load).
    effect(() => {
      const running = this.runInProgress();
      untracked(() => {
        if (this.wasRunInProgress && !running) {
          this.announcer.announce(PLAN_EDITABLE_AGAIN_ANNOUNCEMENT);
        }
        this.wasRunInProgress = running;
      });
    });
    this.deckExport.watchVersion();
    this.nodeFlow.watchAddress();
    this.versionFlow.watchAddress(this.view, this.projectId);
    // Once per version: asks for the findings' explanations and the commentary; a store skips a version it has.
    effect(() => {
      if (this.showsCommentary() && this.plan.plan() !== null) {
        untracked(() => {
          void this.risks.requestForVersionOnScreen(this.projectId());
          void this.commentary.requestForVersionOnScreen(this.projectId());
        });
      }
    });
  }

  focusHeading(): void {
    this.focus.heading();
  }

  protected retryLoad(): void {
    void this.versionFlow.reload(this.projectId());
  }

  /** The new run is followed on Requirements, which shows its progress until the blueprint is ready. */
  protected async afterNewRunStarted(): Promise<void> {
    if (this.planning.error() === null || this.planning.run()?.status !== 'PlanReady') {
      await this.router.navigate(['/projects', this.projectId(), 'documents']);
    }
  }

  /** The view switch keeps focus; the new view starts at the top and has no dialog open. */
  protected switchLayout(value: string): void {
    void this.router.navigate([], {
      relativeTo: this.route,
      queryParams: { view: value === 'charts' ? 'charts' : null, item: null },
      queryParamsHandling: 'merge',
    });
    this.focus.whenRendered(() => {
      // The scroll root belongs to the shared view layout, which exposes it only by this attribute.
      const scrollRoot = this.host.nativeElement.querySelector<HTMLElement>('[data-scroll-root]');
      scrollRoot?.scrollTo({ top: 0 });
    });
  }

  protected openRisksSheet(): void {
    this.suggestionsFlow.closeSheet();
    this.riskFlow.openSheet();
  }

  protected async applyFilters(query: PlanFilterQuery): Promise<void> {
    await this.plan.applyFilter(query);
    writeFilterToUrl(this.router, this.route, this.plan.filter());
  }

  /** Shows the whole plan; focus goes to Search, as the button that was pressed is gone. */
  protected clearFilters(): void {
    void this.applyFilters({}).then(() => {
      this.focus.whenRendered(() => {
        this.filterBar()?.focusSearch();
      });
    });
  }

  protected async saveEstimate(change: EstimateChangeRequest): Promise<void> {
    this.planning.dismissError();
    const outcome = await this.plan.changeEstimate(change.taskId, change.estimatedHours);
    if (outcome === 'invalid') {
      this.focus.toHoursField();
    } else {
      this.focus.afterWrite(outcome, () => {
        this.focus.afterEstimateSaved();
      });
    }
  }

  /** A link or a reload with filters in the address shows the filtered plan, once per page. */
  private restoreFiltersFromUrl(view: PlanView): void {
    if (view !== 'plan' || this.restoredFilters) {
      return;
    }
    this.restoredFilters = true;
    const query = filterQueryOf(this.route.snapshot.queryParamMap);
    if (Object.keys(query).length > 0) {
      void this.plan.applyFilter(query);
    }
  }
}
