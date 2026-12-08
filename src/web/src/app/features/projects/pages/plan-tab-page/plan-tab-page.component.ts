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
import { ConfirmDialog } from '../../../../shared/ui/confirm-dialog/confirm-dialog';
import { ErrorState } from '../../../../shared/ui/error-state/error-state';
import { SkeletonRows } from '../../../../shared/ui/skeleton-rows/skeleton-rows';
import { SummaryLine } from '../../../../shared/ui/summary-line/summary-line';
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
import { PlanningRunPanelComponent } from '../../components/planning-run-panel/planning-run-panel.component';
import { PeopleTableComponent } from '../../components/people-table/people-table.component';
import { PlanVersionComparisonComponent } from '../../components/plan-version-comparison/plan-version-comparison.component';
import { WhatIfDialogComponent } from '../../components/what-if-dialog/what-if-dialog.component';
import { PlanVersionsDialogComponent } from '../../components/plan-versions-dialog/plan-versions-dialog.component';
import { ReadOnlyVersionBannerComponent } from '../../components/read-only-version-banner/read-only-version-banner.component';
import { PlanSummaryComponent } from '../../components/plan-summary/plan-summary.component';
import {
  CHARTS_LOADING_LABEL,
  PLAN_LOAD_FAILED_HEADING,
  PLAN_LOADING_LABEL,
  PLAN_MISSING_HEADING,
  PLAN_MISSING_MESSAGE,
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
import { PLANNING_LOAD_FAILED_MESSAGE } from '../../data-access/planning-messages';
import { PlanningRunStore } from '../../data-access/planning-run.store';
import { type EstimateChangeRequest, type PlanFilterQuery } from '../../models/plan.model';
import { PLAN_LAYOUT_OPTIONS, type PlanView, planViewOf, layoutOf } from '../../plan-page-view';
import { type ProjectTabPage } from '../../project-tab-page';
import { DocumentAnnouncer } from '../../data-access/document-announcer.store';
import { PlanNodeDialogFlow } from './plan-node-dialog-flow';
import { PlanPageFocus } from './plan-page-focus';
import { PlanPinFlow } from './plan-pin-flow';
import { PlanRisksFlow } from './plan-risks-flow';
import { PlanSuggestionsFlow } from './plan-suggestions-flow';
import { PlanVersionsFlow } from './plan-versions-flow';
import { WhatIfFlow } from './what-if-flow';

const SKELETON_ROWS = 6;

/**
 * The Plan tab. The frame loads the plan once the latest run is Plan ready; this page shows it
 * (summary, filters, the plan tree with its node dialog, people) and handles estimate edits and a new run.
 * After the blueprint is approved and until the plan is ready it shows the live run instead.
 * The API decides every number; the page wires the stores to the components and moves focus.
 */
@Component({
  selector: 'rm-plan-tab-page',
  imports: [
    ActionBar,
    AllocationCommentaryComponent,
    Button,
    ConfirmDialog,
    DetailsPanel,
    EmptyState,
    ErrorState,
    Icon,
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
    PlanningRunPanelComponent,
    ReadOnlyVersionBannerComponent,
    RiskFindingsListComponent,
    RouterLink,
    SegmentedControl,
    SkeletonRows,
    SummaryLine,
    ViewLayout,
  ],
  templateUrl: './plan-tab-page.component.html',
  styleUrl: './plan-tab-page.component.scss',
  providers: [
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
  protected readonly announcer = inject(DocumentAnnouncer);
  private readonly focus = inject(PlanPageFocus);
  protected readonly tree = inject(PlanTreeStore);

  protected readonly skeletonRows = SKELETON_ROWS;
  protected readonly loadingLabel = PLAN_LOADING_LABEL;
  protected readonly failedHeading = PLAN_LOAD_FAILED_HEADING;
  protected readonly failedMessage = PLANNING_LOAD_FAILED_MESSAGE;
  protected readonly missingHeading = PLAN_MISSING_HEADING;
  protected readonly missingMessage = PLAN_MISSING_MESSAGE;
  protected readonly viewOptions = PLAN_LAYOUT_OPTIONS;
  protected readonly chartsLoadingLabel = CHARTS_LOADING_LABEL;
  /** Below 600px the summary drops the epic and story counts. */
  protected readonly isMediumOrWider = matchesMedia(MEDIUM_AND_UP_QUERY);

  private readonly queryParams = toSignal(this.route.queryParamMap, {
    initialValue: this.route.snapshot.queryParamMap,
  });
  /** Breakdown or Charts, from `?view=charts` in the address. */
  protected readonly layout = computed(() => layoutOf(this.queryParams().get('view')));

  protected readonly view = computed<PlanView>(() =>
    planViewOf({
      runLoadStatus: this.planning.loadStatus(),
      run: this.planning.run(),
      planLoadStatus: this.plan.loadStatus(),
      plan: this.plan.plan(),
    }),
  );

  private readonly selected = inject(PlanSelectionStore);
  /** The open node; null once the plan no longer has it. */
  protected readonly selection = this.selected.selection;
  protected readonly hiddenByFilters = this.selected.hiddenByFilters;
  protected readonly hasNoTasks = computed(() => (this.plan.plan()?.totals.taskCount ?? 0) === 0);
  protected readonly matchesNothing = computed(
    () => this.plan.isFiltered() && this.tree.rows().length === 0,
  );
  protected readonly showsAlert = computed(
    () =>
      this.view() === 'plan' &&
      (this.plan.alert() !== null ||
        this.planning.error() !== null ||
        this.nodeFlow.notice() !== null),
  );
  protected readonly suggestionsExpanded = computed(() =>
    this.commentary.isSuggestionsExpanded(this.projectId()),
  );
  protected readonly risksExpanded = computed(() => this.risks.isExpanded(this.projectId()));
  /** The titles of the plan's tasks: a bottleneck names its dependants by ID only. */
  protected readonly riskTaskTitles = computed<ReadonlyMap<string, string>>(
    () => new Map([...this.plan.tasksById()].map(([taskId, task]) => [taskId, task.title])),
  );
  /** The Why of the open task. */
  protected readonly taskCommentary = this.selected.taskCommentary;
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
  private readonly runPanel = viewChild(PlanningRunPanelComponent);
  private readonly nodeDialog = viewChild(PlanNodeDialogComponent);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  private restoredFilters = false;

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
        this.focus.planViewChanged(view);
      });
    });
    this.nodeFlow.watchAddress();
    this.versionFlow.watchAddress(this.view, this.projectId);
    // Once per version: the findings are already on screen, this asks for their explanations and the
    // commentary; each store ignores a version it has already asked for.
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

  /** Reads again what failed: the run when that could not be read, otherwise the plan. */
  protected retryLoad(): void {
    if (this.planning.loadStatus() === 'failed') {
      void this.planning.loadLatest(this.projectId());
    } else {
      void this.versionFlow.reload(this.projectId());
    }
  }

  protected async retryRun(): Promise<void> {
    await this.planning.retry();
    if (this.planning.error() === null) {
      this.focus.whenRendered(() => {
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

  /** The view switch keeps focus; the new view starts at the top and has no dialog open. */
  protected switchLayout(value: string): void {
    void this.router.navigate([], {
      relativeTo: this.route,
      queryParams: { view: value === 'charts' ? 'charts' : null, item: null },
      queryParamsHandling: 'merge',
    });
    this.focus.whenRendered(() => {
      // The scroll root belongs to the shared view layout, which exposes it only by this attribute.
      this.host.nativeElement
        .querySelector<HTMLElement>('[data-scroll-root]')
        ?.scrollTo({ top: 0 });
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
