import { type PlanningRun, type TechBlueprint, type TechChoice } from '../models/planning.model';
import { PROJECT_ID } from './projects.testing';

export const RUN_ID = '22222222-2222-2222-2222-222222222222';

export function planningRun(overrides: Partial<PlanningRun> = {}): PlanningRun {
  return {
    runId: RUN_ID,
    projectId: PROJECT_ID,
    status: 'Running',
    stage: 'Analysing',
    chunksAnalysed: 3,
    chunkTotal: 10,
    failure: null,
    canRetry: false,
    createdAt: '2026-01-01T09:00:00Z',
    updatedAt: '2026-01-01T09:01:00Z',
    ...overrides,
  };
}

export function techChoice(overrides: Partial<TechChoice> = {}): TechChoice {
  return {
    layer: 'Hosting',
    technology: 'Azure App Service',
    skillName: 'Azure',
    origin: 'Mandated',
    poolHolderCount: 2,
    potentialGap: false,
    rationale: 'The requirements name Azure.',
    evidence: [
      {
        evidenceId: 'E3',
        quote: 'The system must run on Azure.',
        documentName: 'spec.pdf',
        location: 'Page 2',
      },
    ],
    replaces: null,
    ...overrides,
  };
}

export function databaseChoice(overrides: Partial<TechChoice> = {}): TechChoice {
  return techChoice({
    layer: 'Database',
    technology: 'PostgreSQL',
    skillName: 'SQL',
    origin: 'PoolAligned',
    poolHolderCount: 4,
    evidence: [],
    ...overrides,
  });
}

export function blueprint(
  choices: readonly TechChoice[] = [techChoice(), databaseChoice()],
  overrides: Partial<TechBlueprint> = {},
): TechBlueprint {
  return {
    runId: RUN_ID,
    status: 'AwaitingBlueprintReview',
    approvedAt: null,
    choices,
    ...overrides,
  };
}
