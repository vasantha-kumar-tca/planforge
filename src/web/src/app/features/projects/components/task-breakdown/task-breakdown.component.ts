import { NgTemplateOutlet } from '@angular/common';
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
import { WIDE_QUERY, matchesMedia } from '../../../../shared/ui/media-query';
import { type EstimateChangeRequest, type PlanTask } from '../../models/plan.model';
import { parseEstimateInput } from './estimate-input';
import { toTaskRows } from './task-row-view';

/**
 * The tasks of a plan version: a data table from 960px, a stack of cards below (one structure at
 * a time). It shows what the API sent, in its order, and lets one row's hours be edited. Text that
 * is not a number is refused here; the API decides everything else and the page shows its message
 * under the field. The page returns focus to a row's Edit button with `focusEditButton` and to the
 * field after a refused value with `focusHoursField`.
 */
@Component({
  selector: 'rm-task-breakdown',
  imports: [Button, EmptyState, NgTemplateOutlet],
  templateUrl: './task-breakdown.component.html',
  styleUrl: './task-breakdown.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class TaskBreakdownComponent {
  readonly tasks = input.required<readonly PlanTask[]>();
  readonly versionNumber = input.required<number>();
  /** The largest estimate the API accepts (`policy.maxTaskHours`), shown in the hint only. */
  readonly maxTaskHours = input.required<number>();
  readonly editingTaskId = input<string | null>(null);
  readonly saving = input(false);
  /** The latest plan version is being read again: Edit is unavailable until it arrives. */
  readonly reloading = input(false);
  /** The API's message for the hours field, shown under it. */
  readonly fieldError = input<string | null>(null);
  readonly editStarted = output<string>();
  readonly editCancelled = output();
  readonly estimateSaved = output<EstimateChangeRequest>();

  protected readonly isTable = matchesMedia(WIDE_QUERY);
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

  /** Moves keyboard focus to the Edit button of a task, if it is shown. */
  focusEditButton(taskId: string): void {
    afterNextRender(
      () => {
        this.host.nativeElement.querySelector<HTMLElement>(`[data-edit="${taskId}"]`)?.focus();
      },
      { injector: this.injector },
    );
  }

  /** Moves keyboard focus back to the hours field, where its message is read through `aria-describedby`. */
  focusHoursField(): void {
    afterNextRender(
      () => {
        this.host.nativeElement.querySelector<HTMLInputElement>('#hours-field')?.focus();
      },
      { injector: this.injector },
    );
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
