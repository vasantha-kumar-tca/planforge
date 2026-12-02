import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { EmptyState } from '../../../../shared/ui/empty-state/empty-state';
import { ProgressBar } from '../../../../shared/ui/progress-bar/progress-bar';
import { type MemberUtilisation } from '../../models/plan.model';
import { FORMER_MEMBER_NAME } from '../task-breakdown/task-row-view';

const NO_AVAILABLE_HOURS = 'No available hours';

interface MemberRowView {
  readonly memberId: string;
  readonly name: string;
  readonly weekly: string;
  readonly leave: string;
  readonly available: string;
  readonly assigned: string;
  /** The API's percentage as text, or "No available hours" when the person has none. */
  readonly percent: string;
  readonly hasHours: boolean;
  readonly assignedHours: number;
  readonly availableHours: number;
  readonly barLabel: string;
}

function toRow(member: MemberUtilisation): MemberRowView {
  const name = member.memberName ?? FORMER_MEMBER_NAME;
  return {
    memberId: member.memberId,
    name,
    weekly: `Weekly ${String(member.weeklyCapacity)} h`,
    leave: `Leave ${String(member.leaveHours)} h`,
    available: `Available ${String(member.availableHours)} h`,
    assigned: `Assigned ${String(member.assignedHours)} of ${String(member.availableHours)} h`,
    percent:
      member.availableHours <= 0 || member.utilisationPercent === null
        ? NO_AVAILABLE_HOURS
        : `${String(member.utilisationPercent)}%`,
    hasHours: member.availableHours > 0,
    assignedHours: member.assignedHours,
    availableHours: member.availableHours,
    barLabel: `${name} utilisation`,
  };
}

/**
 * Each person's capacity and load, as the API computed it. It shows the numbers and adds no
 * overload rule or colour of its own.
 */
@Component({
  selector: 'rm-utilisation-summary',
  imports: [EmptyState, ProgressBar],
  templateUrl: './utilisation-summary.component.html',
  styleUrl: './utilisation-summary.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class UtilisationSummaryComponent {
  readonly members = input.required<readonly MemberUtilisation[]>();

  protected readonly rows = computed(() => this.members().map(toRow));
}
