/** One person's assigned hours against their available hours. Numbers come from the API. */
export interface LoadRow {
  readonly memberId: string;
  readonly memberName: string | null;
  readonly assignedHours: number;
  readonly availableHours: number;
  readonly utilisationPercent: number | null;
}
