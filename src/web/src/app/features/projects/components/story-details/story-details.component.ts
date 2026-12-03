import {
  ChangeDetectionStrategy,
  Component,
  type ElementRef,
  input,
  output,
  viewChild,
} from '@angular/core';
import { Icon } from '../../../../shared/ui/icon/icon';
import { type NodeDetailsView } from '../../data-access/plan-node-details';

/**
 * The body of the Plan tab's details panel for one story: its epic (a link), owner, tasks, hours,
 * gaps and assignees. It shows the figures it is given and adds none.
 */
@Component({
  selector: 'rm-story-details',
  imports: [Icon],
  templateUrl: './story-details.component.html',
  styleUrl: './story-details.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class StoryDetailsComponent {
  readonly story = input.required<NodeDetailsView>();
  /** The user chose the epic above the story: emits its id. */
  readonly epicRequested = output<string>();

  private readonly heading = viewChild.required<ElementRef<HTMLElement>>('heading');

  /** Moves keyboard focus to the heading, when the panel opens or shows another row. */
  focusHeading(): void {
    this.heading().nativeElement.focus();
  }
}
