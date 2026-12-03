import {
  type MemberUtilisation,
  type PlanTask,
  type PlanVersion,
  type TaskAssignment,
} from '../models/plan.model';
import { type PlanningRun, type TechBlueprint, type TechChoice } from '../models/planning.model';
import { MEMBER_ANNA, MEMBER_BEN, planHierarchy } from './plan-hierarchy.testing';
import { PROJECT_ID } from './projects.testing';

export const RUN_ID = '22222222-2222-2222-2222-222222222222';
export const VERSION_ID = '33333333-3333-3333-3333-333333333333';
export { MEMBER_ANNA, MEMBER_BEN };

export function taskAssignment(overrides: Partial<TaskAssignment> = {}): TaskAssignment {
  return { memberId: MEMBER_ANNA, memberName: 'Anna Berg', hours: 16, ...overrides };
}

export function planTask(overrides: Partial<PlanTask> = {}): PlanTask {
  return {
    taskId: 'T1',
    title: 'Set up the database',
    layer: 'Database',
    skillName: 'SQL',
    minimumProficiency: 3,
    estimatedHours: 16,
    dependsOn: [],
    assignments: [taskAssignment()],
    unassignedReason: null,
    storyId: 'S1.1',
    epicId: 'E1',
    status: 'Assigned',
    ...overrides,
  };
}

export function memberUtilisation(overrides: Partial<MemberUtilisation> = {}): MemberUtilisation {
  return {
    memberId: MEMBER_ANNA,
    memberName: 'Anna Berg',
    weeklyCapacity: 40,
    leaveHours: 8,
    availableHours: 72,
    assignedHours: 36,
    utilisationPercent: 50,
    ...overrides,
  };
}

/**
 * Version 1: epic E1 (data model: a database task; services: an API task split over two people)
 * and epic E2 (dashboard: one task nobody is qualified for).
 */
export function planVersion(overrides: Partial<PlanVersion> = {}): PlanVersion {
  return {
    versionId: VERSION_ID,
    number: 1,
    runId: RUN_ID,
    createdAt: '2026-03-05T14:30:00',
    projectWeeks: 2,
    basedOnVersionId: null,
    basedOnVersionNumber: null,
    estimateChange: null,
    policy: { capacityCeiling: 0.9, minimumSplitHours: 4, maxTaskHours: 80 },
    tasks: [
      planTask(),
      planTask({
        taskId: 'T2',
        title: 'Build the API',
        layer: 'Backend',
        skillName: 'C#',
        estimatedHours: 20,
        storyId: 'S1.2',
        dependsOn: ['T1'],
        assignments: [
          taskAssignment({ hours: 12 }),
          taskAssignment({ memberId: MEMBER_BEN, memberName: 'Ben Cole', hours: 8 }),
        ],
      }),
      planTask({
        taskId: 'T3',
        title: 'Design the dashboard',
        layer: 'Frontend',
        skillName: 'Angular',
        estimatedHours: 10,
        dependsOn: ['T1', 'T2'],
        assignments: [],
        unassignedReason: 'NoQualifiedMember',
        storyId: 'S2.1',
        epicId: 'E2',
        status: 'SkillGap',
      }),
    ],
    members: [
      memberUtilisation(),
      memberUtilisation({
        memberId: MEMBER_BEN,
        memberName: 'Ben Cole',
        availableHours: 0,
        assignedHours: 0,
        utilisationPercent: null,
      }),
    ],
    ...planHierarchy(),
    ...overrides,
  };
}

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
