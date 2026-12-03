import { ChangeDetectionStrategy, Component, input, output } from '@angular/core';
import { type NodeDetailsView } from '../../data-access/plan-node-details';
import { Icon } from '../../../../shared/ui/icon/icon';
import { NodeChildrenTableComponent } from '../node-children-table/node-children-table.component';

/**
 * The body of the Plan tab's dialog for one epic: its stories, tasks, hours and gaps, and a table of
 * its stories. It shows the figures it is given (the API's roll-up) and adds none; an epic has no people list.
 */
@Component({
  selector: 'rm-epic-details',
  imports: [Icon, NodeChildrenTableComponent],
  templateUrl: './epic-details.component.html',
  styleUrl: './epic-details.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class EpicDetailsComponent {
  readonly epic = input.required<NodeDetailsView>();
  /** The user chose a story of the table: emits its id. */
  readonly storyRequested = output<string>();
}
