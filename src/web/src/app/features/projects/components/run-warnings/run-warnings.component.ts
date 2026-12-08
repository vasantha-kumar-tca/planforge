import { ChangeDetectionStrategy, Component, input } from '@angular/core';
import { Icon } from '../../../../shared/ui/icon/icon';
import { type PlanningWarning } from '../../models/planning.model';

/**
 * What the run could not do while it ran, for example that external documentation was unavailable.
 * Shown in the run panel in every status, and above the blueprint and the plan once the run has moved on;
 * nothing is drawn when there are no warnings.
 */
@Component({
  selector: 'rm-run-warnings',
  imports: [Icon],
  templateUrl: './run-warnings.component.html',
  styleUrl: './run-warnings.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class RunWarningsComponent {
  readonly warnings = input.required<readonly PlanningWarning[]>();
}
