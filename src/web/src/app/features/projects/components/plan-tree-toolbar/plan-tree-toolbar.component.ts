import { ChangeDetectionStrategy, Component, output } from '@angular/core';
import { Button } from '../../../../shared/ui/button/button';
import { nextUniqueId } from '../../../../shared/ui/unique-id';

/**
 * The toolbar directly above the plan tree: a heading that names the tree and the two actions
 * that act only on it. The page decides when it shows, which is exactly when the tree shows.
 */
@Component({
  selector: 'rm-plan-tree-toolbar',
  imports: [Button],
  templateUrl: './plan-tree-toolbar.component.html',
  styleUrl: './plan-tree-toolbar.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class PlanTreeToolbarComponent {
  readonly expandAll = output();
  readonly collapseAll = output();

  protected readonly headingId = nextUniqueId('rm-tree-toolbar');
}
