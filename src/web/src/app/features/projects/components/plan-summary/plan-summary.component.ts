import { DatePipe } from '@angular/common';
import {
  ChangeDetectionStrategy,
  Component,
  type ElementRef,
  computed,
  input,
  output,
  viewChild,
} from '@angular/core';
import { Button } from '../../../../shared/ui/button/button';
import { type EstimateChange, type PlanTask, type PlanTotals } from '../../models/plan.model';

/** The id the page gives the start error, so the button can point at it with `aria-describedby`. */
export const PLAN_START_ERROR_ID = 'plan-start-error';
const PLAN_START_HINT_ID = 'plan-start-hint';

function taskCount(count: number): string {
  return `${String(count)} ${count === 1 ? 'task' : 'tasks'}`;
}

/**
 * The heading of a plan version: its number, when it was made, the estimate edit that made it,
 * and the totals the API computed, with the button that starts a new run. Nothing is calculated
 * here. The page moves focus to the heading with `focusHeading`.
 */
@Component({
  selector: 'rm-plan-summary',
  imports: [Button, DatePipe],
  templateUrl: './plan-summary.component.html',
  styleUrl: './plan-summary.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class PlanSummaryComponent {
  readonly number = input.required<number>();
  readonly createdAt = input.required<string>();
  readonly basedOnVersionNumber = input<number | null>(null);
  readonly estimateChange = input<EstimateChange | null>(null);
  readonly totals = input.required<PlanTotals>();
  /** The tasks of this version, to name the task the estimate change is about. */
  readonly tasks = input.required<readonly PlanTask[]>();
  /** A start of a new run is in flight. */
  readonly busy = input(false);
  /** The latest plan version is being read again: a text cue shows and Start new run is unavailable. */
  readonly reloading = input(false);
  /** The message of a failed start, shown by the page in its alert area; the button is described by it. */
  readonly startError = input<string | null>(null);
  readonly startNewRequested = output();

  protected readonly changeText = computed(() => {
    const change = this.estimateChange();
    if (change === null) {
      return null;
    }
    const title =
      this.tasks().find((task) => task.taskId === change.taskId)?.title ?? change.taskId;
    return `Changed the estimate of "${title}" from ${String(change.fromHours)} h to ${String(change.toHours)} h.`;
  });
  protected readonly basedOnText = computed(() => {
    const based = this.basedOnVersionNumber();
    return based === null ? null : `Based on version ${String(based)}.`;
  });
  protected readonly unassignedText = computed(() => {
    const { unassignedHours, unassignedTaskCount } = this.totals();
    return `Unassigned ${String(unassignedHours)} h (${taskCount(unassignedTaskCount)})`;
  });
  protected readonly noticeText = computed(() => {
    const count = this.totals().unassignedTaskCount;
    return count === 1
      ? '1 task is unassigned. See the table.'
      : `${String(count)} tasks are unassigned. See the table.`;
  });
  /** The hint always; the page's start error too when there is one. */
  protected readonly startDescribedBy = computed(() =>
    this.startError() === null
      ? PLAN_START_HINT_ID
      : `${PLAN_START_HINT_ID} ${PLAN_START_ERROR_ID}`,
  );
  protected readonly hasUnassigned = computed(() => this.totals().unassignedTaskCount > 0);

  private readonly heading = viewChild<ElementRef<HTMLElement>>('heading');

  focusHeading(): void {
    this.heading()?.nativeElement.focus();
  }
}
