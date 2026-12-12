import {
  type AllocationSuggestion,
  type MemberUtilisation,
  type PlanCommentary,
  type PlanTask,
  type PlanVersion,
  type TaskAssignment,
} from '../models/plan.model';
import {
  type AgentText,
  type ExternalCall,
  type ExternalReference,
  type ExternalToolUsage,
  type PlanningRun,
  type PlanningWarning,
  type TechBlueprint,
  type TechChoice,
} from '../models/planning.model';
import { MEMBER_ANNA, MEMBER_BEN, VERSION_ID, planHierarchy } from './plan-hierarchy.testing';
import { noRisks } from './risk.testing';
import { PROJECT_ID } from './projects.testing';

export const RUN_ID = '22222222-2222-2222-2222-222222222222';
export { MEMBER_ANNA, MEMBER_BEN, VERSION_ID };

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
    pinnedMemberId: null,
    pinnedMemberName: null,
    storyId: 'S1.1',
    epicId: 'E1',
    status: 'Assigned',
    ...overrides,
  };
}

/** The commentary of a version nobody has asked for yet. */
export function notRequestedCommentary(versionId = VERSION_ID): PlanCommentary {
  return { versionId, status: 'NotRequested', explanations: [], suggestions: [], rejected: [] };
}

export function allocationSuggestion(
  overrides: Partial<AllocationSuggestion> = {},
): AllocationSuggestion {
  return {
    suggestionId: 'SG1',
    reason: 'Ben can take T1 so Anna has room for T2.',
    pins: [{ taskId: 'T1', memberId: MEMBER_BEN, memberName: 'Ben Cole' }],
    hoursChanges: [
      { memberId: MEMBER_ANNA, memberName: 'Anna Berg', fromHours: 36, toHours: 20 },
      { memberId: MEMBER_BEN, memberName: 'Ben Cole', fromHours: 8, toHours: 24 },
    ],
    newlyAssignedTaskIds: ['T3'],
    movedTasks: [],
    ...overrides,
  };
}

/** Ready commentary of `planVersion()`: two explanations, one suggestion, one rejected. */
export function readyCommentary(overrides: Partial<PlanCommentary> = {}): PlanCommentary {
  return {
    versionId: VERSION_ID,
    status: 'Ready',
    explanations: [
      {
        taskId: 'T1',
        memberId: MEMBER_ANNA,
        memberName: 'Anna Berg',
        text: 'Anna knows SQL.',
        skillGroupingHint: null,
      },
      {
        taskId: 'T3',
        memberId: null,
        memberName: null,
        text: 'Nobody has Angular.',
        skillGroupingHint: null,
      },
    ],
    suggestions: [allocationSuggestion()],
    rejected: [
      {
        reason: 'Ben could take T2 to free Anna.',
        rejectionReason: 'MemberNotQualified',
        affectedTaskId: 'T2',
        pins: [{ taskId: 'T2', memberId: MEMBER_BEN, memberName: 'Ben Cole' }],
      },
    ],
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
    isCurrent: true,
    origin: 'PlanningRun',
    restoredFromVersionNumber: null,
    scope: { mode: 'EntirePool', teamIds: [], teamNames: [] },
    estimateChange: null,
    pinChanges: null,
    appliedSuggestionId: null,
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
    commentary: notRequestedCommentary(),
    risks: noRisks(),
    placeholders: [],
    ...overrides,
  };
}

/** One draft line an agent has written so far; the stage is a planning stage, or empty for commentary. */
export function agentText(overrides: Partial<AgentText> = {}): AgentText {
  return {
    stage: 'DecomposingTasks',
    agentName: 'TaskDecomposer',
    attempt: 1,
    line: 1,
    text: 'Set up CI',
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
    warnings: [],
    clarification: null,
    createdAt: '2026-01-01T09:00:00Z',
    updatedAt: '2026-01-01T09:01:00Z',
    scope: { mode: 'EntirePool', teamIds: [], teamNames: [] },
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
    references: [],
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
    externalTools: null,
    citedPages: [],
    discussionLimits: { maxTurns: 8, maxMessageCharacters: 500 },
    ...overrides,
  };
}

export function externalReference(overrides: Partial<ExternalReference> = {}): ExternalReference {
  return {
    sourceName: 'MicrosoftLearn',
    sourceDisplayName: 'Microsoft Learn',
    title: 'Overview of ASP.NET Core',
    url: 'https://learn.microsoft.com/aspnet/core/introduction-to-aspnet-core',
    ...overrides,
  };
}

export function externalToolUsage(overrides: Partial<ExternalToolUsage> = {}): ExternalToolUsage {
  return {
    agentName: 'SolutionArchitect',
    agentDisplayName: 'Solution Architect',
    sources: [
      {
        sourceName: 'MicrosoftLearn',
        sourceDisplayName: 'Microsoft Learn',
        calls: 3,
        refused: 1,
        failed: 0,
        unavailable: false,
      },
    ],
    ...overrides,
  };
}

export function externalCall(overrides: Partial<ExternalCall> = {}): ExternalCall {
  return {
    runId: RUN_ID,
    stage: 'DesigningBlueprint',
    agentName: 'SolutionArchitect',
    agentDisplayName: 'Solution Architect',
    sourceName: 'MicrosoftLearn',
    sourceDisplayName: 'Microsoft Learn',
    toolName: 'microsoft_docs_search',
    toolKind: 'Search',
    callNumber: 1,
    status: 'Running',
    refusal: null,
    target: 'Azure Service Bus',
    ...overrides,
  };
}

export function planningWarning(overrides: Partial<PlanningWarning> = {}): PlanningWarning {
  return {
    stage: 'DesigningBlueprint',
    code: 'ExternalToolsUnavailable',
    message:
      'External documentation was unavailable while designing the blueprint. The blueprint was made without it.',
    ...overrides,
  };
}
