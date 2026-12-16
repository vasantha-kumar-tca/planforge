import { type PlanningRun } from '../models/planning.model';
import { planningRun } from './planning.testing';

/** A run that ended because the documents do not describe something to build. */
export function clarifiedRun(overrides: Partial<PlanningRun> = {}): PlanningRun {
  return planningRun({
    status: 'NeedsClarification',
    stage: 'CheckingScope',
    clarification: {
      reason: 'NotBuildable',
      summary: 'A story about heartbreak.',
      questions: ['Which system should be built?', 'Who will use it?'],
    },
    ...overrides,
  });
}
