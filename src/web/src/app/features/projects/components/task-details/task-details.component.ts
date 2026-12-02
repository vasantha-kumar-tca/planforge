import {
  ChangeDetectionStrategy,
  Component,
  type ElementRef,
  input,
  viewChild,
} from '@angular/core';
import { type TaskRowView } from '../task-table/task-row-view';

/**
 * The body of the Plan tab's details panel for one task: its layer, skill, hours, who does it (or
 * why nobody does) and what it depends on. It shows the row it is given and decides nothing.
 */
@Component({
  selector: 'rm-task-details',
  templateUrl: './task-details.component.html',
  styleUrl: './task-details.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class TaskDetailsComponent {
  readonly task = input.required<TaskRowView>();

  private readonly heading = viewChild.required<ElementRef<HTMLElement>>('heading');

  /** Moves keyboard focus to the heading, when the panel opens. */
  focusHeading(): void {
    this.heading().nativeElement.focus();
  }
}
