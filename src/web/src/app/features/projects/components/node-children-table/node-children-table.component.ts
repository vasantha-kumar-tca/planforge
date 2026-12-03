import { ChangeDetectionStrategy, Component, input, output } from '@angular/core';
import { nextUniqueId } from '../../../../shared/ui/unique-id';
import { type ChildRowView } from '../../data-access/plan-node-details';

/**
 * The stories of an epic or the tasks of a story, as a table under its own heading inside the node
 * dialog. Each name opens that node (the dialog shows it in place). Below 600px each row stacks, its
 * cells labelled. It prints the rows it is given and decides nothing.
 */
@Component({
  selector: 'rm-node-children-table',
  templateUrl: './node-children-table.component.html',
  styleUrl: './node-children-table.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class NodeChildrenTableComponent {
  readonly rows = input.required<readonly ChildRowView[]>();
  /** The h3 above the table, which is also its accessible name: "Stories in this epic". */
  readonly heading = input.required<string>();
  /** The heading of the first column, "Story" or "Task". */
  readonly nameHeading = input.required<string>();
  /** The heading of the second column: "Owner" for stories, "Assigned to" for tasks. */
  readonly whoHeading = input.required<string>();
  /** Stories have a task count; tasks do not. */
  readonly showsTaskCount = input(false);
  /** Shown instead of the table when the filters leave no row. */
  readonly emptyText = input.required<string>();
  readonly opened = output<string>();

  protected readonly headingId = nextUniqueId('children-heading');
}
