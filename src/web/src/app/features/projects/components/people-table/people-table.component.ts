import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { type MemberUtilisation } from '../../models/plan.model';
import { FORMER_MEMBER_NAME } from '../../../../shared/format/former-member-name';

const NO_AVAILABLE_HOURS = 'No available hours';

interface PersonRowView {
  readonly memberId: string;
  readonly name: string;
  /** "{assigned} of {available} h". */
  readonly hours: string;
  /** The API's percentage as text, or "No available hours" when the person has none. */
  readonly utilisation: string;
}

function toRow(member: MemberUtilisation): PersonRowView {
  return {
    memberId: member.memberId,
    name: member.memberName ?? FORMER_MEMBER_NAME,
    hours: `${String(member.assignedHours)} of ${String(member.availableHours)} h`,
    utilisation:
      member.availableHours <= 0 || member.utilisationPercent === null
        ? NO_AVAILABLE_HOURS
        : `${String(member.utilisationPercent)}%`,
  };
}

/**
 * Each person's load, as the API computed it: assigned of available hours and the utilisation.
 * It adds no overload rule or colour of its own.
 */
@Component({
  selector: 'rm-people-table',
  templateUrl: './people-table.component.html',
  styleUrl: './people-table.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class PeopleTableComponent {
  readonly members = input.required<readonly MemberUtilisation[]>();

  protected readonly rows = computed(() => this.members().map(toRow));
}
