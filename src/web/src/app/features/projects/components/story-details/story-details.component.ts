import { ChangeDetectionStrategy, Component, input, output } from '@angular/core';
import { Icon } from '../../../../shared/ui/icon/icon';
import { type NodeDetailsView } from '../../data-access/plan-node-details';
import { NodeChildrenTableComponent } from '../node-children-table/node-children-table.component';

/**
 * The body of the Plan tab's dialog for one story: its owner, tasks, hours and gaps, and a table
 * of its tasks. It shows the figures it is given and adds none; the epic above it is the breadcrumb.
 */
@Component({
  selector: 'rm-story-details',
  imports: [Icon, NodeChildrenTableComponent],
  templateUrl: './story-details.component.html',
  styleUrl: './story-details.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class StoryDetailsComponent {
  readonly story = input.required<NodeDetailsView>();
  /** The user chose a task of the table: emits its id. */
  readonly taskRequested = output<string>();
}
