import { ChangeDetectionStrategy, Component, computed, input, model } from '@angular/core';
import { FORMER_MEMBER_NAME } from '../../format/former-member-name';
import { Button } from '../button/button';
import type { HeadingLevel } from '../heading-level';
import type { LoadRow } from './load-row';

interface LoadBar {
  readonly row: LoadRow;
  readonly name: string;
  readonly assignedWidthPercent: number;
  readonly capacityPositionPercent: number;
  readonly value: string;
  readonly utilisation: string;
}

/**
 * One bar per person: assigned hours, with a marker at their available hours. Bars share one scale
 * (the larger of assigned and available across all people). Same "Table view" toggle and always-present table as the stacked chart.
 */
@Component({
  selector: 'rm-load-chart',
  imports: [Button],
  templateUrl: './load-chart.html',
  styleUrl: './load-chart.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class LoadChart {
  readonly heading = input.required<string>();
  readonly headingLevel = input<HeadingLevel>(3);
  readonly rows = input.required<readonly LoadRow[]>();
  /** Shown instead of the bars when there are no rows. */
  readonly emptyMessage = input('No people to show.');
  /** True while the data is being refreshed. */
  readonly busy = input(false);
  /** Whether the table replaces the bars. Two-way: `[(tableView)]`. */
  readonly tableView = model(false);

  protected readonly bars = computed<readonly LoadBar[]>(() => {
    const rows = this.rows();
    const longest = Math.max(0, ...rows.flatMap((row) => [row.assignedHours, row.availableHours]));
    const positionOf = (hours: number): number => (longest > 0 ? (hours / longest) * 100 : 0);
    return rows.map((row) => ({
      row,
      name: row.memberName ?? FORMER_MEMBER_NAME,
      assignedWidthPercent: positionOf(row.assignedHours),
      capacityPositionPercent: positionOf(row.availableHours),
      value:
        row.utilisationPercent === null
          ? `${String(row.assignedHours)} h · No available hours`
          : `${String(row.assignedHours)} of ${String(row.availableHours)} h · ${String(row.utilisationPercent)}%`,
      utilisation:
        row.utilisationPercent === null
          ? 'No available hours'
          : `${String(row.utilisationPercent)}%`,
    }));
  });

  protected toggleTableView(): void {
    this.tableView.update((on) => !on);
  }
}
