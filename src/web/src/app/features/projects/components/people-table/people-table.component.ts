import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { type MemberUtilisation } from '../../models/plan.model';
import { type PlanPlaceholder } from '../../models/what-if.model';
import { FORMER_MEMBER_NAME } from '../../../../shared/format/former-member-name';

const NO_AVAILABLE_HOURS = 'No available hours';

interface PersonRowView {
  readonly memberId: string;
  readonly name: string;
  /** "{assigned} of {available} h". */
  readonly hours: string;
  /** The API's percentage as text, or "No available hours" when the person has none. */
  readonly utilisation: string;
  /** The person was added by a Rebalance change to this version only. */
  readonly isPlaceholder: boolean;
}

function toRow(member: MemberUtilisation, placeholder: PlanPlaceholder | undefined): PersonRowView {
  return {
    memberId: member.memberId,
    name: placeholder?.label ?? member.memberName ?? FORMER_MEMBER_NAME,
    isPlaceholder: placeholder !== undefined,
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
  /** The people a Rebalance change added to this version; each is tagged with the word "Placeholder". */
  readonly placeholders = input<readonly PlanPlaceholder[]>([]);

  protected readonly rows = computed(() =>
    this.members().map((member) =>
      toRow(
        member,
        this.placeholders().find((placeholder) => placeholder.memberId === member.memberId),
      ),
    ),
  );
}
