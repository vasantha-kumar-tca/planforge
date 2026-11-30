import {
  ChangeDetectionStrategy,
  Component,
  ElementRef,
  computed,
  inject,
  input,
  output,
  viewChild,
} from '@angular/core';
import { Button } from '../../../../shared/ui/button/button';
import { EmptyState } from '../../../../shared/ui/empty-state/empty-state';
import { FitPanel } from '../../../../shared/ui/fit-panel/fit-panel';
import { nextUniqueId } from '../../../../shared/ui/unique-id';
import { type PoolSkill } from '../../models/skill-alias.model';

export type SkillRowAction = 'edit' | 'delete';

interface SkillRow {
  readonly key: string;
  readonly name: string;
  readonly holdersLabel: string;
  /** "Alias group. Also counts: ..." for a confirmed group, null for an ungrouped skill. */
  readonly aliasLine: string | null;
  readonly aliasGroupId: string | null;
  readonly editLabel: string;
  readonly deleteLabel: string;
}

function toRow(skill: PoolSkill): SkillRow {
  const holders = skill.holderCount === 1 ? 'holder' : 'holders';
  return {
    key: skill.aliasGroupId ?? skill.name,
    name: skill.name,
    holdersLabel: `${String(skill.holderCount)} ${holders}`,
    aliasLine:
      skill.aliasGroupId === null ? null : `Alias group. Also counts: ${skill.aliases.join(', ')}`,
    aliasGroupId: skill.aliasGroupId,
    editLabel: `Edit alias group ${skill.name}`,
    deleteLabel: `Delete alias group ${skill.name}`,
  };
}

/**
 * The skills in the pool with their holder counts, in the order the API sends them. A confirmed
 * group is one row with one total; its aliases are listed by name only. It counts, sorts and
 * compares nothing: the API decides all of that. The page can move focus into it.
 */
@Component({
  selector: 'rm-skills-panel',
  imports: [Button, EmptyState, FitPanel],
  templateUrl: './skills-panel.component.html',
  styleUrl: './skills-panel.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SkillsPanelComponent {
  readonly skills = input.required<readonly PoolSkill[]>();
  /** Edit was pressed on a confirmed group's row; the value is the group's id. */
  readonly editGroupRequested = output<string>();
  readonly deleteGroupRequested = output<string>();

  protected readonly headingId = nextUniqueId('rm-skills-heading');
  protected readonly rows = computed(() => this.skills().map(toRow));

  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly heading = viewChild.required<ElementRef<HTMLElement>>('heading');
  private readonly panel = viewChild.required(FitPanel);

  focusHeading(): void {
    this.heading().nativeElement.focus();
  }

  /**
   * Scrolls a group's row into view in the panel without moving focus, so a changed total is
   * visible next to the list the user is working in. Returns false when the row is not shown.
   */
  revealRow(aliasGroupId: string): boolean {
    const row = Array.from(
      this.host.nativeElement.querySelectorAll<HTMLElement>('li[data-row-group-id]'),
    ).find((candidate) => candidate.dataset['rowGroupId'] === aliasGroupId);
    if (row === undefined) {
      return false;
    }
    this.panel().reveal(row);
    return true;
  }

  /** Moves focus to a group row's Edit or Delete, found by group id. Returns false when absent. */
  focusRowAction(aliasGroupId: string, action: SkillRowAction): boolean {
    const buttons = Array.from(
      this.host.nativeElement.querySelectorAll<HTMLButtonElement>('button[data-action]'),
    );
    const match = buttons.find(
      (button) => button.dataset['groupId'] === aliasGroupId && button.dataset['action'] === action,
    );
    match?.focus();
    return match !== undefined;
  }
}
