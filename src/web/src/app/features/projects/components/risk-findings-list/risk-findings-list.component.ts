import {
  ChangeDetectionStrategy,
  Component,
  type ElementRef,
  computed,
  input,
  output,
  viewChild,
} from '@angular/core';
import { NgTemplateOutlet } from '@angular/common';
import { Button } from '../../../../shared/ui/button/button';
import { EmptyState } from '../../../../shared/ui/empty-state/empty-state';
import { Icon } from '../../../../shared/ui/icon/icon';
import { nextUniqueId } from '../../../../shared/ui/unique-id';
import { FORMER_MEMBER_NAME } from '../../../../shared/format/former-member-name';
import {
  NO_RECOMMENDATION_TEXT,
  type RiskTaskTitles,
  toRiskRows,
} from '../../data-access/risk-view';
import {
  type PlanRisks,
  type RisksUnavailableReason,
  type RisksViewState,
} from '../../models/risk.model';
import { SourceLinksComponent } from '../source-links/source-links.component';
import { RiskSummaryStripComponent } from '../risk-summary-strip/risk-summary-strip.component';

/** `region` sits above the tree; `row` is the one tappable line on a narrow screen; `sheet` is the body inside the sheet. */
export type RiskLayout = 'region' | 'row' | 'sheet';

const INTRO = 'Checked against skills and capacity. Explanations by the Gap & Risk Reviewer (AI).';
const FILTER_SENTENCE = 'Covers the whole plan, not only the filtered tasks.';
const EXPLANATION_PENDING = 'Explanation coming…';

/**
 * The gaps and risks of the plan version on screen: a count per kind, then the findings in four
 * groups. It words what the API found and never compares a number with a threshold. People and
 * tasks are buttons that ask the page to show them.
 */
@Component({
  selector: 'rm-risk-findings-list',
  imports: [
    Button,
    EmptyState,
    Icon,
    NgTemplateOutlet,
    RiskSummaryStripComponent,
    SourceLinksComponent,
  ],
  templateUrl: './risk-findings-list.component.html',
  styleUrl: './risk-findings-list.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class RiskFindingsListComponent {
  readonly layout = input<RiskLayout>('region');
  readonly risks = input.required<PlanRisks>();
  readonly viewState = input.required<RisksViewState>();
  readonly unavailableReason = input<RisksUnavailableReason | null>(null);
  readonly filtersOn = input(false);
  readonly expanded = input(true);
  /** A new plan version is being read. */
  readonly reloading = input(false);
  /** The findings whose task list is open. */
  readonly openFindingIds = input<ReadonlySet<string>>(new Set());
  /** Task titles by ID, for the dependants of a bottleneck, which the API names by ID only. */
  readonly taskTitles = input<RiskTaskTitles>(new Map());

  readonly taskRequested = output<string>();
  readonly memberRequested = output<string>();
  readonly retryRequested = output();
  readonly expandedChange = output<boolean>();
  readonly openRequested = output();
  readonly findingToggled = output<string>();

  protected readonly headingId = nextUniqueId('rm-risks-heading');
  protected readonly bodyId = nextUniqueId('rm-risks-body');
  protected readonly intro = INTRO;
  protected readonly filterSentence = FILTER_SENTENCE;
  protected readonly removedMember = FORMER_MEMBER_NAME;
  protected readonly noRecommendation = NO_RECOMMENDATION_TEXT;
  protected readonly explanationPending = EXPLANATION_PENDING;

  private readonly disclosure = viewChild<ElementRef<HTMLButtonElement>>('disclosure');
  private readonly rowButton = viewChild<ElementRef<HTMLButtonElement>>('rowButton');
  private readonly sheetSection = viewChild<ElementRef<HTMLElement>>('sheetSection');

  protected readonly rows = computed(() => toRiskRows(this.risks(), this.taskTitles()));
  protected readonly total = computed(() => {
    const summary = this.risks().summary;
    return (
      summary.unassignableCount +
      summary.overloadedCount +
      summary.busFactorCount +
      summary.bottleneckCount
    );
  });
  protected readonly headingText = computed(() => `Gaps and risks (${String(this.total())})`);
  protected readonly isBodyShown = computed(() => this.layout() === 'sheet' || this.expanded());
  protected readonly isPending = computed(() => this.viewState() === 'loading');
  protected readonly isBusy = computed(() => this.isPending() || this.reloading());
  protected readonly emptyMessage = computed(
    () =>
      `Every task is assigned, no one is at or above ${String(this.risks().policy.overloadThresholdPercent)} % of their hours, and every skill has more than one holder.`,
  );

  /** After a retry the pressed button is gone: focus goes to the disclosure (the row or the sheet elsewhere). */
  focusDisclosure(): void {
    (this.disclosure() ?? this.rowButton() ?? this.sheetSection())?.nativeElement.focus();
  }
}
