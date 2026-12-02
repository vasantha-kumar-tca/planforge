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
  output,
  signal,
  untracked,
} from '@angular/core';
import { Button } from '../../../../shared/ui/button/button';
import { EmptyState } from '../../../../shared/ui/empty-state/empty-state';
import { IconButton } from '../../../../shared/ui/icon-button/icon-button';
import { Icon } from '../../../../shared/ui/icon/icon';
import { OverflowMenu } from '../../../../shared/ui/overflow-menu/overflow-menu';
import { StatusChip } from '../../../../shared/ui/status-chip/status-chip';
import { type EstimateChangeRequest, type PlanTask } from '../../models/plan.model';
import { parseEstimateInput } from './estimate-input';
import { toTaskRows } from './task-row-view';

function taskSelector(taskId: string): string {
  return `[data-task="${CSS.escape(taskId)}"]`;
}

/**
 * The tasks of a plan version as a table: Task (the row's one button, which opens its details),
 * Layer, Assignee, Hours, Status and the row actions. It shows what the API sent, in its order,
 * and lets one row's hours be edited in place. Text that is not a number is refused here; the
 * API decides everything else and the page shows its message under the field. The page returns
 * focus to a row's Edit button with `focusEditButton` and to the field after a refused value
 * with `focusHoursField`.
 *
 * Below 600px a table cannot reflow, so each row becomes a grid and the cells carry explicit
 * table roles to keep the semantics.
 */
@Component({
  selector: 'rm-task-table',
  imports: [Button, EmptyState, Icon, IconButton, OverflowMenu, StatusChip],
  templateUrl: './task-table.component.html',
  styleUrl: './task-table.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class TaskTableComponent {
  readonly tasks = input.required<readonly PlanTask[]>();
  readonly versionNumber = input.required<number>();
  /** The largest estimate the API accepts (`policy.maxTaskHours`), shown in the hint only. */
  readonly maxTaskHours = input.required<number>();
  readonly editingTaskId = input<string | null>(null);
  readonly saving = input(false);
  /** The latest plan version is being read again: editing is unavailable until it arrives. */
  readonly reloading = input(false);
  /** The API's message for the hours field, shown under it. */
  readonly fieldError = input<string | null>(null);
  /** The task whose details are open: its row is highlighted. */
  readonly selectedTaskId = input<string | null>(null);
  /** The id of the details panel, named by the open row's button in `aria-controls`. */
  readonly panelId = input<string | null>(null);
  readonly detailsRequested = output<string>();
  readonly editStarted = output<string>();
  readonly editCancelled = output();
  readonly estimateSaved = output<EstimateChangeRequest>();

  protected readonly rows = computed(() => toTaskRows(this.tasks()));
  protected readonly caption = computed(
    () => `Task breakdown, plan version ${String(this.versionNumber())}`,
  );
  protected readonly hint = computed(
    () => `Enter hours above 0, up to ${String(this.maxTaskHours())}.`,
  );
  /** What the user typed for the open editor, as text. */
  protected readonly draft = signal('');
  /** A message from the check before sending, else the API's message. */
  protected readonly draftError = signal<string | null>(null);
  protected readonly shownError = computed(() => this.draftError() ?? this.fieldError());
  protected readonly describedBy = computed(() =>
    this.shownError() === null ? 'hours-hint' : 'hours-hint hours-error',
  );

  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly injector = inject(Injector);

  constructor() {
    effect(() => {
      const taskId = this.editingTaskId();
      if (taskId !== null) {
        untracked(() => {
          this.openEditor(taskId);
        });
      }
    });
  }

  /** Moves keyboard focus to a task's button that opens its details. */
  focusTask(taskId: string): void {
    this.focusAfterRender([taskSelector(taskId)]);
  }

  /**
   * Moves keyboard focus to the Edit button of a task. Below 600px the actions are not shown, so
   * focus goes to the task's own button instead of falling to the page (WCAG 2.4.3).
   */
  focusEditButton(taskId: string): void {
    this.focusAfterRender([`[data-edit="${CSS.escape(taskId)}"]`, taskSelector(taskId)]);
  }

  /** Moves keyboard focus back to the hours field, where its message is read through `aria-describedby`. */
  focusHoursField(): void {
    this.focusAfterRender(['#hours-field']);
  }

  protected onMenu(taskId: string, id: string): void {
    if (id === 'open') {
      this.detailsRequested.emit(taskId);
    } else if (id === 'edit') {
      this.editStarted.emit(taskId);
    }
  }

  protected save(taskId: string): void {
    if (!this.saving()) {
      const input = parseEstimateInput(this.draft());
      if (input.error === null) {
        this.estimateSaved.emit({ taskId, estimatedHours: input.hours });
      } else {
        this.draftError.set(input.error);
        this.focusHoursField();
      }
    }
  }

  protected typed(text: string): void {
    this.draft.set(text);
    this.draftError.set(null);
  }

  protected cancel(taskId: string): void {
    if (!this.saving()) {
      this.editCancelled.emit();
      this.focusEditButton(taskId);
    }
  }

  /** Focuses the first of the selectors that matches an element which is shown. */
  private focusAfterRender(selectors: readonly string[]): void {
    afterNextRender(
      () => {
        for (const selector of selectors) {
          const element = this.host.nativeElement.querySelector<HTMLElement>(selector);
          if (element?.checkVisibility() === true) {
            element.focus();
            return;
          }
        }
      },
      { injector: this.injector },
    );
  }

  private openEditor(taskId: string): void {
    const task = this.tasks().find((candidate) => candidate.taskId === taskId);
    this.draft.set(task === undefined ? '' : String(task.estimatedHours));
    this.draftError.set(null);
    afterNextRender(
      () => {
        const field = this.host.nativeElement.querySelector<HTMLInputElement>('#hours-field');
        field?.focus();
        field?.select();
      },
      { injector: this.injector },
    );
  }
}
