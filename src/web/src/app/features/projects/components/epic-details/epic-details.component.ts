import {
  ChangeDetectionStrategy,
  Component,
  type ElementRef,
  input,
  viewChild,
} from '@angular/core';
import { type NodeDetailsView } from '../../data-access/plan-node-details';
import { Icon } from '../../../../shared/ui/icon/icon';

/**
 * The body of the Plan tab's details panel for one epic: its stories, tasks, hours, gaps and the
 * people on it. It shows the figures it is given (the API's roll-up) and adds none.
 */
@Component({
  selector: 'rm-epic-details',
  imports: [Icon],
  templateUrl: './epic-details.component.html',
  styleUrl: './epic-details.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class EpicDetailsComponent {
  readonly epic = input.required<NodeDetailsView>();

  private readonly heading = viewChild.required<ElementRef<HTMLElement>>('heading');

  /** Moves keyboard focus to the heading, when the panel opens. */
  focusHeading(): void {
    this.heading().nativeElement.focus();
  }
}
