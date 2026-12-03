/** One bar of a stacked bar chart. Every number comes from the API; the chart adds nothing up. */
export interface StackedBarRow {
  readonly key: string;
  readonly label: string;
  readonly assignedHours: number;
  readonly unassignedHours: number;
  readonly skillGapHours: number;
  readonly totalHours: number;
}
