import { NgTemplateOutlet } from '@angular/common';
import {
  ChangeDetectionStrategy,
  Component,
  ElementRef,
  computed,
  inject,
  input,
  output,
} from '@angular/core';
import { Button } from '../../../../shared/ui/button/button';
import { MEDIUM_AND_UP_QUERY, matchesMedia } from '../../../../shared/ui/media-query';
import { SkillChip } from '../../../../shared/ui/skill-chip/skill-chip';
import { type MemberSkill, type TeamMember } from '../../data-access/models/team-member.model';
import { formatHours } from '../../hours-format';

export type MemberRowAction = 'edit' | 'delete';

interface MemberRow {
  readonly id: string;
  readonly name: string;
  /** The team name, or "No team". */
  readonly team: string;
  /** The bare number, for the table column whose header names the unit. */
  readonly hours: string;
  /** The number with its unit, for the stacked list that has no column header. */
  readonly hoursLabel: string;
  /** The total years for the table cell, or null when not recorded. */
  readonly years: number | null;
  /** The sentence for the stacked list, which has no column header. */
  readonly yearsLabel: string;
  readonly skills: readonly MemberSkill[];
  readonly editLabel: string;
  readonly deleteLabel: string;
}

const NO_TEAM_LABEL = 'No team';

function yearsLabelOf(years: number | null): string {
  if (years === null) {
    return 'Experience not recorded';
  }
  return `${String(years)} ${years === 1 ? 'year' : 'years'} of experience`;
}

function toRow(member: TeamMember): MemberRow {
  return {
    id: member.id,
    name: member.name,
    team: member.teamName ?? NO_TEAM_LABEL,
    hours: formatHours(member.weeklyCapacityHours),
    hoursLabel: `${formatHours(member.weeklyCapacityHours)} h per week`,
    years: member.yearsOfExperience,
    yearsLabel: yearsLabelOf(member.yearsOfExperience),
    skills: member.skills,
    editLabel: `Edit ${member.name}`,
    deleteLabel: `Delete ${member.name}`,
  };
}

/**
 * The team members, one row each, in the order given: a data table from 600px, a stacked list
 * below (one structure at a time, never both). It shows what the API sent and asks for Edit or
 * Delete by member `id`; it decides nothing. The page can return focus to a row button with
 * `focusAction`.
 */
@Component({
  selector: 'rm-team-member-list',
  imports: [Button, NgTemplateOutlet, SkillChip],
  templateUrl: './team-member-list.component.html',
  styleUrl: './team-member-list.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class TeamMemberListComponent {
  readonly members = input.required<readonly TeamMember[]>();
  readonly editRequested = output<string>();
  readonly deleteRequested = output<string>();

  protected readonly isTable = matchesMedia(MEDIUM_AND_UP_QUERY);
  protected readonly rows = computed(() => this.members().map(toRow));

  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);

  /** The element to reveal for a member's row; the page hands it to the panel that scrolls. */
  rowElement(memberId: string): HTMLElement | undefined {
    return this.findAction(memberId, 'edit');
  }

  /** Moves focus to a row's Edit or Delete button, found by member `id` so a rename cannot lose it. */
  focusAction(memberId: string, action: MemberRowAction): void {
    this.findAction(memberId, action)?.focus();
  }

  private findAction(memberId: string, action: MemberRowAction): HTMLButtonElement | undefined {
    const buttons =
      this.host.nativeElement.querySelectorAll<HTMLButtonElement>('button[data-action]');
    return Array.from(buttons).find(
      (button) => button.dataset['memberId'] === memberId && button.dataset['action'] === action,
    );
  }
}
