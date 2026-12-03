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
import { toSignal } from '@angular/core/rxjs-interop';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { ActionBar } from '../../../../shared/ui/action-bar/action-bar';
import { Button } from '../../../../shared/ui/button/button';
import { DetailsPanel } from '../../../../shared/ui/details-panel/details-panel';
import { EmptyState } from '../../../../shared/ui/empty-state/empty-state';
import { ErrorState } from '../../../../shared/ui/error-state/error-state';
import { SkeletonRows } from '../../../../shared/ui/skeleton-rows/skeleton-rows';
import { SummaryLine } from '../../../../shared/ui/summary-line/summary-line';
import { SegmentedControl } from '../../../../shared/ui/segmented-control/segmented-control';
import { MEDIUM_AND_UP_QUERY, matchesMedia } from '../../../../shared/ui/media-query';
import { nextUniqueId } from '../../../../shared/ui/unique-id';
import { ViewLayout } from '../../../../shared/ui/view-layout/view-layout';
import { PlanChartsComponent } from '../../components/plan-charts/plan-charts.component';
import { EpicDetailsComponent } from '../../components/epic-details/epic-details.component';
import { PlanFilterBarComponent } from '../../components/plan-filter-bar/plan-filter-bar.component';
import { PlanTreeComponent } from '../../components/plan-tree/plan-tree.component';
import { StoryDetailsComponent } from '../../components/story-details/story-details.component';
import { PlanningRunPanelComponent } from '../../components/planning-run-panel/planning-run-panel.component';
import { PeopleTableComponent } from '../../components/people-table/people-table.component';
import { PlanSummaryComponent } from '../../components/plan-summary/plan-summary.component';
import { TaskDetailsComponent } from '../../components/task-details/task-details.component';
import {
  CHARTS_LOADING_LABEL,
  PLAN_LOAD_FAILED_HEADING,
  PLAN_LOADING_LABEL,
  PLAN_MISSING_HEADING,
  PLAN_MISSING_MESSAGE,
} from '../../data-access/plan-messages';
import { focusKeyAfterLosingTask } from '../../data-access/plan-selection';
import { PlanSelectionStore } from '../../data-access/plan-selection.store';
import { filterQueryOf, writeFilterToUrl } from '../../data-access/plan-filter-query';
import { PlanTreeStore } from '../../data-access/plan-tree.store';
import { PlanStore } from '../../data-access/plan.store';
import { DocumentAnnouncer } from '../../data-access/document-announcer.store';
import { PLANNING_LOAD_FAILED_MESSAGE } from '../../data-access/planning-messages';
import { PlanningRunStore } from '../../data-access/planning-run.store';
import { type EstimateChangeRequest, type PlanFilterQuery } from '../../models/plan.model';
import { PLAN_LAYOUT_OPTIONS, type PlanView, planViewOf, layoutOf } from '../../plan-page-view';
import { type ProjectTabPage } from '../../project-tab-page';

const SKELETON_ROWS = 6;

/**
 * The Plan tab. The frame loads the plan once the latest run is Plan ready; this page shows it
 * (summary, filters, the plan tree with its details panel, people) and handles estimate edits and a new run.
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
    EpicDetailsComponent,
    ErrorState,
    PeopleTableComponent,
    PlanChartsComponent,
    PlanFilterBarComponent,
    PlanSummaryComponent,
    PlanTreeComponent,
    PlanningRunPanelComponent,
    RouterLink,
    SegmentedControl,
    SkeletonRows,
    StoryDetailsComponent,
    SummaryLine,
    TaskDetailsComponent,
    ViewLayout,
  ],
  templateUrl: './plan-tab-page.component.html',
  styleUrl: './plan-tab-page.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class PlanTabPageComponent implements ProjectTabPage {
  /** Bound from the frame route's `:projectId`. */
  readonly projectId = input.required<string>();

  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);
  protected readonly planning = inject(PlanningRunStore);
  protected readonly plan = inject(PlanStore);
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
  protected readonly detailsPanelId = nextUniqueId('rm-details-panel');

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
  protected readonly panelHeading = this.selected.panelHeading;
  protected readonly hasNoTasks = computed(() => (this.plan.plan()?.totals.taskCount ?? 0) === 0);
  protected readonly matchesNothing = computed(
    () => this.plan.isFiltered() && this.tree.rows().length === 0,
  );
  protected readonly showsAlert = computed(
    () => this.view() === 'plan' && (this.plan.alert() !== null || this.planning.error() !== null),
  );
  protected readonly offersProjects = computed(
    () => this.plan.alert()?.backToProjects === true || this.planning.projectGone(),
  );

  private readonly injector = inject(Injector);
  private readonly announcer = inject(DocumentAnnouncer);
  private readonly heading = viewChild<ElementRef<HTMLElement>>('heading');
  private readonly treeGrid = viewChild(PlanTreeComponent);
  private readonly filterBar = viewChild(PlanFilterBarComponent);
  private readonly errorState = viewChild(ErrorState);
  private readonly alerts = viewChild<ElementRef<HTMLElement>>('alerts');
  private readonly runPanel = viewChild(PlanningRunPanelComponent);
  private readonly taskDetails = viewChild(TaskDetailsComponent);
  private readonly storyDetails = viewChild(StoryDetailsComponent);
  private readonly epicDetails = viewChild(EpicDetailsComponent);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  /** The user watched the run: it stays set through the loading of the plan that follows. */
  private watchedTheRun = false;
  private restoredFilters = false;

  constructor() {
    effect(() => {
      const view = this.view();
      untracked(() => {
        this.restoreFiltersFromUrl(view);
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

  protected select(key: string): void {
    this.selected.open(key);
    this.afterRender(() => {
      (this.taskDetails() ?? this.storyDetails() ?? this.epicDetails())?.focusHeading();
    });
  }

  /** The view switch keeps focus; the new view starts at the top and has no panel open. */
  protected switchLayout(value: string): void {
    this.selected.close();
    void this.router.navigate([], {
      relativeTo: this.route,
      queryParams: { view: value === 'charts' ? 'charts' : null },
      queryParamsHandling: 'merge',
    });
    this.afterRender(() => {
      // The scroll root belongs to the shared view layout, which exposes it only by this attribute.
      this.host.nativeElement
        .querySelector<HTMLElement>('[data-scroll-root]')
        ?.scrollTo({ top: 0 });
    });
  }

  /** A link inside the panel: the target row opens in the tree and its details replace these. */
  protected followLink(key: string): void {
    this.tree.reveal(key);
    this.select(key);
  }

  protected closePanel(): void {
    const key = this.selected.selectedKey();
    this.selected.close();
    if (key !== null) {
      this.afterRender(() => {
        this.treeGrid()?.focusRow(key);
      });
    }
  }

  /** The editor opens in the tree, so the panel closes first. */
  protected editSelected(taskId: string): void {
    this.selected.close();
    this.plan.startEdit(taskId);
  }

  protected async applyFilters(query: PlanFilterQuery): Promise<void> {
    await this.plan.applyFilter(query);
    writeFilterToUrl(this.router, this.route, this.plan.filter());
  }

  /** Shows the whole plan; focus goes to Search, as the button that was pressed is gone. */
  protected clearFilters(): void {
    void this.applyFilters({}).then(() => {
      this.afterRender(() => {
        this.filterBar()?.focusSearch();
      });
    });
  }

  protected retryFilter(): void {
    void this.plan.retryFilter();
  }

  protected async saveEstimate(change: EstimateChangeRequest): Promise<void> {
    this.planning.dismissError();
    const outcome = await this.plan.changeEstimate(change.taskId, change.estimatedHours);
    if (outcome === 'saved') {
      this.focusAfterSave(change.taskId);
    } else if (outcome === 'invalid') {
      this.treeGrid()?.focusHoursField();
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

  /** The Edit button; when the filters no longer show the task, its story, its epic or the first row. */
  private focusAfterSave(taskId: string): void {
    const grid = this.treeGrid();
    const keys = this.tree.rows().map((row) => row.key);
    if (keys.includes(taskId)) {
      grid?.focusEditButton(taskId);
      return;
    }
    this.announcer.announce(`${taskId} no longer matches the filters.`);
    const fallback = focusKeyAfterLosingTask(this.selected.taskRow(taskId), keys);
    if (fallback !== null) {
      grid?.focusRow(fallback);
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

  private afterRender(callback: () => void): void {
    afterNextRender(callback, { injector: this.injector });
  }
}
