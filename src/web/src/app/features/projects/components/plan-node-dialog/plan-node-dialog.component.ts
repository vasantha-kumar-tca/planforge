import {
  ChangeDetectionStrategy,
  Component,
  Injector,
  afterNextRender,
  computed,
  effect,
  inject,
  input,
  output,
  untracked,
  viewChild,
} from '@angular/core';
import { Button } from '../../../../shared/ui/button/button';
import { Dialog } from '../../../../shared/ui/dialog/dialog';
import { type TaskCommentaryView } from '../../data-access/commentary-view';
import { type EstimateChangeRequest } from '../../models/plan.model';
import { readOnlyNoteMessage } from '../../data-access/plan-version-messages';
import { dialogTitleOf, type PlanSelection } from '../../data-access/plan-selection';
import { EpicDetailsComponent } from '../epic-details/epic-details.component';
import { PinControlComponent } from '../pin-control/pin-control.component';
import { StoryDetailsComponent } from '../story-details/story-details.component';
import { TaskDetailsComponent } from '../task-details/task-details.component';

/**
 * The Plan tab's dialog for one epic, story or task (docs/ux/plan-hierarchy.md). It shows the node it
 * is given, with its breadcrumb, the hours editor and the pin buttons for a task, and a status line for
 * screen readers. It owns no state: the page decides what is open, what is saved and where focus goes.
 * When the open item is gone (a new plan version) it says so and offers Close.
 */
@Component({
  selector: 'rm-plan-node-dialog',
  imports: [
    Button,
    Dialog,
    EpicDetailsComponent,
    PinControlComponent,
    StoryDetailsComponent,
    TaskDetailsComponent,
  ],
  templateUrl: './plan-node-dialog.component.html',
  styleUrl: './plan-node-dialog.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class PlanNodeDialogComponent {
  readonly open = input(false);
  /** The open node; null when `itemId` is not in the plan version on screen. */
  readonly selection = input<PlanSelection | null>(null);
  /** The id in the address: the title when the node is gone. */
  readonly itemId = input.required<string>();
  /** The plan version on screen, for "{id} is not in plan version {n}.". */
  readonly versionNumber = input.required<number>();
  /** The task is open but the filters hide it in the tree. */
  readonly hiddenByFilters = input(false);
  /** The "Why" of the open task. */
  readonly commentary = input<TaskCommentaryView | null>(null);
  readonly editing = input(false);
  readonly saving = input(false);
  /** An older version is on screen: no Edit estimate and no pin; a note says why. */
  readonly readOnly = input(false);
  readonly fieldError = input<string | null>(null);
  readonly maxTaskHours = input.required<number>();
  /** The task being unpinned. */
  readonly unpinning = input(false);
  /** A new plan version is loading: the body is busy and the footer buttons are unavailable. */
  readonly busy = input(false);
  /** The text of the dialog's own status region (the page's region is behind the modal). */
  readonly statusText = input('');

  readonly navigated = output<string>();
  readonly closed = output();
  readonly editStarted = output<string>();
  readonly editCancelled = output();
  /** The hours typed for the open task, with its id. */
  readonly estimateSaved = output<EstimateChangeRequest>();
  readonly pinRequested = output<string>();
  readonly unpinRequested = output<string>();

  protected readonly heading = computed(() => {
    const selection = this.selection();
    return selection === null ? this.itemId() : dialogTitleOf(selection);
  });
  /** The open task, for the footer buttons; null for an epic, a story or a node that is gone. */
  protected readonly openTask = computed(() => {
    const selection = this.selection();
    return selection?.kind === 'task' ? selection : null;
  });
  protected readonly readOnlyNote = computed(() => readOnlyNoteMessage(this.versionNumber()));
  protected readonly unavailable = computed(() => this.busy() || this.saving());
  protected readonly goneText = computed(
    () => `${this.itemId()} is not in plan version ${String(this.versionNumber())}.`,
  );
  protected readonly hiddenText = computed(
    () => `${this.itemId()} no longer matches the filters. It is hidden in the tree.`,
  );

  private readonly dialog = viewChild.required(Dialog);
  private readonly taskDetails = viewChild(TaskDetailsComponent);
  private readonly pinControl = viewChild(PinControlComponent);
  private readonly injector = inject(Injector);

  /** The title of the last render while open; null while closed, so a fresh open keeps its own focus. */
  private shownHeading: string | null = null;

  constructor() {
    // The user moved inside the open dialog (breadcrumb, table link): the new title is read first.
    effect(() => {
      const heading = this.heading();
      const open = this.open();
      untracked(() => {
        const moved = open && this.shownHeading !== null && this.shownHeading !== heading;
        this.shownHeading = open ? heading : null;
        if (moved && !this.editing()) {
          afterNextRender(
            () => {
              this.dialog().focusTitle();
            },
            { injector: this.injector },
          );
        }
      });
    });
  }

  focusHoursField(): void {
    afterNextRender(
      () => {
        this.taskDetails()?.focusHoursField();
      },
      { injector: this.injector },
    );
  }

  /** Back to the Pin button after the pin dialog closed. */
  focusPinButton(): void {
    this.pinControl()?.focusPinButton();
  }

  /** Back to Edit estimate after the editor closed. */
  focusEditButton(): void {
    afterNextRender(
      () => {
        this.dialog().focusIn('[data-edit-estimate]');
      },
      { injector: this.injector },
    );
  }

  /** The editor lives in the open task, so a save always names it; with no task open there is nothing to save. */
  protected saveEstimate(estimatedHours: number): void {
    const task = this.openTask();
    if (task !== null) {
      this.estimateSaved.emit({ taskId: task.key, estimatedHours });
    }
  }

  protected cancelEdit(): void {
    this.editCancelled.emit();
    this.focusEditButton();
  }
}
