import { ChangeDetectionStrategy, Component, computed, input, model } from '@angular/core';
import { Button } from '../button/button';
import type { HeadingLevel } from '../heading-level';
import type { StackedBarRow } from './stacked-bar-row';

type SegmentKind = 'assigned' | 'unassigned' | 'gap';

interface Segment {
  readonly kind: SegmentKind;
  readonly hours: number;
  /** Width as a percentage of the longest bar; drawing only. */
  readonly widthPercent: number;
}

interface Bar {
  readonly row: StackedBarRow;
  readonly name: string;
  readonly segments: readonly Segment[];
}

interface LegendEntry {
  readonly kind: SegmentKind;
  readonly label: string;
}

const LEGEND: readonly LegendEntry[] = [
  { kind: 'assigned', label: 'Assigned' },
  { kind: 'unassigned', label: 'Unassigned' },
  { kind: 'gap', label: 'Skill gap' },
];

/**
 * Horizontal stacked bars: Assigned, Unassigned and Skill gap hours per row, plus a "Table view"
 * toggle. Screen readers always get the table; the bars are hidden from them. Bars share one scale
 * (the largest `totalHours`).
 */
@Component({
  selector: 'rm-stacked-bar-chart',
  imports: [Button],
  templateUrl: './stacked-bar-chart.html',
  styleUrl: './stacked-bar-chart.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class StackedBarChart {
  readonly heading = input.required<string>();
  readonly headingLevel = input<HeadingLevel>(3);
  readonly rows = input.required<readonly StackedBarRow[]>();
  /** The first table column, for example "Epic", "Layer" or "Skill". */
  readonly rowHeading = input('Name');
  /** Whether each name starts with its key ("E1 Foundations"); off when the key is the name. */
  readonly showsKey = input(true);
  /** Shown instead of the bars when there are no rows. */
  readonly emptyMessage = input('No data to show.');
  /** True while the data is being refreshed. */
  readonly busy = input(false);
  /** Whether the table replaces the bars. Two-way: `[(tableView)]`. */
  readonly tableView = model(false);

  protected readonly bars = computed<readonly Bar[]>(() => {
    const rows = this.rows();
    const showsKey = this.showsKey();
    const longest = Math.max(0, ...rows.map((row) => row.totalHours));
    const widthOf = (hours: number): number => (longest > 0 ? (hours / longest) * 100 : 0);
    return rows.map((row) => {
      const parts: readonly { kind: SegmentKind; hours: number }[] = [
        { kind: 'assigned', hours: row.assignedHours },
        { kind: 'unassigned', hours: row.unassignedHours },
        { kind: 'gap', hours: row.skillGapHours },
      ];
      const segments = parts
        .filter((part) => part.hours > 0)
        .map((part) => ({ ...part, widthPercent: widthOf(part.hours) }));
      return { row, name: showsKey ? `${row.key} ${row.label}` : row.label, segments };
    });
  });

  protected readonly legend = computed(() => {
    const present = new Set(this.bars().flatMap((bar) => bar.segments.map((s) => s.kind)));
    return LEGEND.filter((entry) => present.has(entry.kind));
  });

  protected toggleTableView(): void {
    this.tableView.update((on) => !on);
  }
}
