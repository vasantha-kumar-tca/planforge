import {
  ChangeDetectionStrategy,
  Component,
  type ElementRef,
  input,
  output,
  viewChild,
} from '@angular/core';
import { Icon } from '../../../../shared/ui/icon/icon';
import { type NodeLink } from '../../data-access/plan-node-details';
import { type TaskCommentaryView } from '../../data-access/commentary-view';
import { type TaskRowView } from '../../data-access/task-row-view';

/**
 * The body of the Plan tab's details panel for one task: its story and epic, layer, skill, hours, who does it (or
 * why nobody does) and what it depends on. It shows the row it is given and decides nothing.
 */
@Component({
  selector: 'rm-task-details',
  imports: [Icon],
  templateUrl: './task-details.component.html',
  styleUrl: './task-details.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class TaskDetailsComponent {
  readonly task = input.required<TaskRowView>();
  /** The story and epic the task sits in, as links; null when the plan no longer lists them. */
  readonly story = input<NodeLink | null>(null);
  readonly epic = input<NodeLink | null>(null);
  /** The "Why" of this task, from the commentary; null while the page has none to give. */
  readonly commentary = input<TaskCommentaryView | null>(null);
  readonly storyRequested = output<string>();
  readonly epicRequested = output<string>();

  private readonly heading = viewChild.required<ElementRef<HTMLElement>>('heading');

  /** Moves keyboard focus to the heading, when the panel opens. */
  focusHeading(): void {
    this.heading().nativeElement.focus();
  }
}
