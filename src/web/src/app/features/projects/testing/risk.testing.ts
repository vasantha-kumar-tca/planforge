import { type PlanRisks } from '../models/risk.model';
import { MEMBER_ANNA, MEMBER_BEN, VERSION_ID } from './plan-hierarchy.testing';

/** A version with no findings: nothing to explain, so it is Ready. */
export function noRisks(versionId = VERSION_ID): PlanRisks {
  return {
    versionId,
    reviewStatus: 'Ready',
    policy: { overloadThresholdPercent: 95, bottleneckMinimumDependants: 3 },
    summary: { unassignableCount: 0, overloadedCount: 0, busFactorCount: 0, bottleneckCount: 0 },
    unassignable: [],
    overloaded: [],
    busFactor: [],
    bottlenecks: [],
    externalTools: null,
    citedPages: [],
  };
}

/** One finding of each kind, explanations not requested yet: what a new version shows first. */
export function notRequestedRisks(versionId = VERSION_ID): PlanRisks {
  return {
    ...noRisks(versionId),
    reviewStatus: 'NotRequested',
    summary: { unassignableCount: 2, overloadedCount: 1, busFactorCount: 1, bottleneckCount: 1 },
    unassignable: [
      {
        findingId: 'R1',
        taskId: 'T3',
        taskTitle: 'Design the dashboard',
        skillName: 'Angular',
        minimumProficiency: 4,
        unassignedReason: 'NoQualifiedMember',
        recommendation: null,
        nearestMember: null,
        narrative: null,
        references: [],
      },
      {
        findingId: 'R2',
        taskId: 'T4',
        taskTitle: 'Search index',
        skillName: 'Elastic',
        minimumProficiency: 3,
        unassignedReason: 'PinnedMemberNotQualified',
        recommendation: null,
        nearestMember: null,
        narrative: null,
        references: [],
      },
    ],
    overloaded: [
      {
        findingId: 'R3',
        memberId: MEMBER_ANNA,
        memberName: 'Anna Berg',
        assignedHours: 250,
        availableHours: 256,
        utilisationPercent: 97.7,
        narrative: null,
        references: [],
      },
    ],
    busFactor: [
      {
        findingId: 'R4',
        skillName: 'React',
        memberId: MEMBER_BEN,
        memberName: 'Ben Cole',
        tasks: [
          { taskId: 'T1', taskTitle: 'Set up the database' },
          { taskId: 'T2', taskTitle: 'Build the API' },
        ],
        narrative: null,
        references: [],
      },
    ],
    bottlenecks: [
      {
        findingId: 'R5',
        taskId: 'T1',
        taskTitle: 'Set up the database',
        dependantCount: 3,
        dependantTaskIds: ['T2', 'T3', 'T4'],
        cause: 'SingleQualifiedMember',
        members: [{ memberId: MEMBER_ANNA, memberName: 'Anna Berg' }],
        narrative: null,
        references: [],
      },
    ],
  };
}

/** The findings of notRequestedRisks() with the reviewer's answer: a Hire, and text on two rows. */
export function readyRisks(versionId = VERSION_ID): PlanRisks {
  const risks = notRequestedRisks(versionId);
  return {
    ...risks,
    reviewStatus: 'Ready',
    unassignable: [
      { ...risks.unassignable[0], recommendation: 'Hire', narrative: 'No one has Angular 4.' },
      risks.unassignable[1],
    ],
    overloaded: [{ ...risks.overloaded[0], narrative: 'Anna is nearly full.' }],
  };
}
