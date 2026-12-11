/**
 * The limits the API enforces, so the screens can hint at them without holding a copy
 * (plan section 3.6, D10 and D16).
 */
export interface TeamMemberRules {
  defaultWeeklyCapacityHours: number;
  maximumWeeklyCapacityHours: number;
  maximumWeeklyCapacityDecimalPlaces: number;
  minimumProficiency: number;
  maximumProficiency: number;
  minimumYearsOfExperience: number;
  maximumYearsOfExperience: number;
  maxTeamNameLength: number;
}
