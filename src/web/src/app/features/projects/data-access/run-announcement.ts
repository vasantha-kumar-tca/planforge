import { type PlanningRun, type PlanningStage } from '../models/planning.model';
import {
  ALLOCATING_ANNOUNCEMENT,
  ANALYSING_ANNOUNCEMENT,
  BLUEPRINT_APPROVED_ANNOUNCEMENT,
  BLUEPRINT_READY_ANNOUNCEMENT,
  CLARIFICATION_COPY,
  CHECKING_SCOPE_ANNOUNCEMENT,
  DECOMPOSING_ANNOUNCEMENT,
  DESIGNING_ANNOUNCEMENT,
  PLAN_READY_ANNOUNCEMENT,
  REVIEWING_RISKS_ANNOUNCEMENT,
} from './planning-messages';

/** What is said when a running run enters a stage. Stages not listed are not announced. */
const STAGE_ANNOUNCEMENTS: Partial<Record<PlanningStage, string>> = {
  CheckingScope: CHECKING_SCOPE_ANNOUNCEMENT,
  Analysing: ANALYSING_ANNOUNCEMENT,
  DesigningBlueprint: DESIGNING_ANNOUNCEMENT,
  DecomposingTasks: DECOMPOSING_ANNOUNCEMENT,
  AllocatingCapacity: ALLOCATING_ANNOUNCEMENT,
  ReviewingRisks: REVIEWING_RISKS_ANNOUNCEMENT,
};

export interface RunAnnouncement {
  readonly text: string;
  readonly kind: 'notice' | 'success';
}

/**
 * What to say when a run changes, or null for silence. Says only the moments the UX spec lists;
 * chunk counts are never announced.
 */
export function runAnnouncementFor(
  previous: PlanningRun | null,
  run: PlanningRun,
): RunAnnouncement | null {
  if (run.status === 'Running') {
    const entered = previous?.runId !== run.runId || previous.stage !== run.stage;
    const text = entered ? STAGE_ANNOUNCEMENTS[run.stage] : undefined;
    return text === undefined ? null : { text, kind: 'notice' };
  }
  return previous?.status === run.status ? null : statusAnnouncement(run);
}

function statusAnnouncement(run: PlanningRun): RunAnnouncement | null {
  switch (run.status) {
    case 'AwaitingBlueprintReview':
      return { text: BLUEPRINT_READY_ANNOUNCEMENT, kind: 'notice' };
    case 'BlueprintApproved':
      return { text: BLUEPRINT_APPROVED_ANNOUNCEMENT, kind: 'success' };
    case 'PlanReady':
      return { text: PLAN_READY_ANNOUNCEMENT, kind: 'success' };
    case 'NeedsClarification':
      return {
        text: CLARIFICATION_COPY[run.clarification?.reason ?? 'NotBuildable'].announcement,
        kind: 'notice',
      };
    default:
      return null;
  }
}
