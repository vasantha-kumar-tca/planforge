import { ChangeDetectionStrategy, Component, computed, input, output } from '@angular/core';
import { Icon } from '../../../../shared/ui/icon/icon';
import { originText } from '../../../../shared/ui/origin-tag/origin-tag';
import { nextUniqueId } from '../../../../shared/ui/unique-id';
import { DiagramIconComponent } from '../tech-logo/diagram-icon.component';
import { TechLogoComponent } from '../tech-logo/tech-logo.component';
import { type ToolingItem, TOOLING_GROUPS } from './architecture-tooling.model';

const YOUR_CHOICE = 'Your choice';

/** A tooling item ready to draw. */
interface ToolingRow {
  readonly item: ToolingItem;
  readonly originWord: string;
  readonly originIcon: string;
  /** "Gap · layer" or just the layer. */
  readonly detail: string;
  readonly accessibleName: string;
}

interface ToolingGroupView {
  readonly title: string;
  readonly headingId: string;
  readonly rows: readonly ToolingRow[];
}

/**
 * "Delivery tooling": the tooling choices that are part of delivering the solution, not of the
 * running system, grouped by what they are for. Each is a button that selects its row in the
 * blueprint table. Collapsed by default so the diagram stays the focus. It only displays what it
 * is given.
 */
@Component({
  selector: 'rm-architecture-tooling',
  imports: [DiagramIconComponent, Icon, TechLogoComponent],
  templateUrl: './architecture-tooling.component.html',
  styleUrl: './architecture-tooling.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ArchitectureToolingComponent {
  readonly items = input.required<readonly ToolingItem[]>();
  /** The id of the item picked elsewhere (its row in the table). */
  readonly highlightedId = input<string | null>(null);
  readonly selected = output<string>();

  protected readonly headingId = nextUniqueId('rm-tooling-heading');
  private readonly groupHeadingPrefix = nextUniqueId('rm-tooling-group');

  protected readonly groups = computed<ToolingGroupView[]>(() =>
    TOOLING_GROUPS.flatMap(({ group, title }) => {
      const rows = this.items()
        .filter((item) => item.group === group)
        .map(rowOf);
      return rows.length === 0
        ? []
        : [{ title, headingId: `${this.groupHeadingPrefix}-${group}`, rows }];
    }),
  );

  /** The one line shown while collapsed: what the tooling is for. */
  protected readonly hint = computed(() =>
    this.groups()
      .map((group) => group.title)
      .join(', '),
  );

  protected readonly heading = computed(() => `Delivery tooling (${String(this.items().length)})`);
}

function rowOf(item: ToolingItem): ToolingRow {
  const originWord = item.origin === null ? YOUR_CHOICE : originText(item.origin);
  // The visible text is "technology, Gap, layer"; the name keeps that order and adds the origin.
  const nameParts = item.potentialGap
    ? [item.technology, 'Gap', item.layer, originWord]
    : [item.technology, item.layer, originWord];
  return {
    item,
    originWord,
    originIcon: item.origin ?? 'YourChoice',
    detail: item.potentialGap ? `Gap · ${item.layer}` : item.layer,
    accessibleName: nameParts.join(', '),
  };
}
