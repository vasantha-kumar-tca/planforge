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
import {
  OverflowMenu,
  type OverflowMenuItem,
} from '../../../../shared/ui/overflow-menu/overflow-menu';
import { type Team } from '../../data-access/models/team.model';

export type TeamRowAction = 'members' | 'menu';

const RENAME_ID = 'rename';
const DELETE_ID = 'delete';

const MENU_ITEMS: readonly OverflowMenuItem[] = [
  { id: RENAME_ID, label: 'Rename' },
  { id: DELETE_ID, label: 'Delete' },
];

interface TeamRow {
  readonly id: string;
  readonly name: string;
  readonly memberCount: number;
  /** The sentence for the stacked list, which has no column header. */
  readonly memberCountLabel: string;
  readonly moreLabel: string;
}

function toRow(team: Team): TeamRow {
  return {
    id: team.id,
    name: team.name,
    memberCount: team.memberCount,
    memberCountLabel: `${String(team.memberCount)} ${team.memberCount === 1 ? 'member' : 'members'}`,
    moreLabel: `More actions for ${team.name}`,
  };
}

/**
 * The teams, one row each, in the order given: a data table from 600px, a stacked list below.
 * Each row asks for Members (the checklist dialog), Rename or Delete by team `id`; it decides
 * nothing. The page can return focus to a row with `focusAction`.
 */
@Component({
  selector: 'rm-team-list',
  imports: [Button, NgTemplateOutlet, OverflowMenu],
  templateUrl: './team-list.component.html',
  styleUrl: './team-list.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class TeamListComponent {
  readonly teams = input.required<readonly Team[]>();
  readonly manageMembers = output<string>();
  readonly rename = output<string>();
  readonly delete = output<string>();

  protected readonly isTable = matchesMedia(MEDIUM_AND_UP_QUERY);
  protected readonly rows = computed(() => this.teams().map(toRow));
  protected readonly menuItems = MENU_ITEMS;

  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);

  /** Moves focus to a row's Members button or its overflow menu trigger, found by team `id`. */
  focusAction(teamId: string, action: TeamRowAction): void {
    const target = this.host.nativeElement.querySelector<HTMLElement>(
      `[data-team-id="${teamId}"] [data-action="${action}"], [data-team-id="${teamId}"][data-action="${action}"]`,
    );
    const focusable = action === 'menu' ? target?.querySelector('button') : target;
    focusable?.focus();
  }

  protected onMenu(teamId: string, itemId: string): void {
    if (itemId === RENAME_ID) {
      this.rename.emit(teamId);
    } else if (itemId === DELETE_ID) {
      this.delete.emit(teamId);
    }
  }
}
