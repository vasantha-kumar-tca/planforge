import { type PlanningScope } from './models/planning.model';

/** The note on a blueprint chosen without the team's skills: no choice can be Pool-Aligned. */
export const BEST_TECHNOLOGY_NOTE =
  "Technology was chosen without the team's skills, so no choice is Pool-Aligned.";

/** The one line that says who a run, plan or plan version was made for. */
export function planningScopeLine(scope: PlanningScope): string {
  switch (scope.mode) {
    case 'Teams':
      return `Scope: Teams: ${scope.teamNames.join(', ')}`;
    case 'BestTechnology':
      return 'Scope: Best technology';
    case 'EntirePool':
      return 'Scope: Entire pool';
  }
}
