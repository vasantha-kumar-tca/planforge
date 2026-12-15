import { type PlanFilterQuery, type PlanVersion } from '../models/plan.model';
import { type EstimateError } from './plan-errors';
import { FILTER_FAILED_MESSAGE, FILTER_INVALID_MESSAGE } from './plan-messages';
import { type LoadStatus } from './projects-outcomes';

/** What happened to an estimate or pin change: the page moves focus differently for each. */
export type EstimateOutcome = 'saved' | 'invalid' | 'reloaded' | 'failed' | 'gone';

/** A suggestion's apply failed: the message shows under that suggestion. */
export interface ApplyError {
  readonly suggestionId: string;
  readonly message: string;
}

/** A message above the task table, with the API's own words below it when it gave some. */
export interface PlanAlert {
  readonly message: string;
  readonly detail: string | null;
  /** The project is gone: the alert offers a link back to the projects. */
  readonly backToProjects: boolean;
  /** The API refused the write because a new run is running: the page reads the run again. */
  readonly runInProgress?: true;
}

export interface PlanState {
  readonly loadStatus: LoadStatus;
  readonly plan: PlanVersion | null;
  readonly editingTaskId: string | null;
  readonly saving: boolean;
  readonly fieldError: string | null;
  readonly alert: PlanAlert | null;
  /** The filters the plan on screen was read with. */
  readonly filter: PlanFilterQuery;
  /** Filters the API could not apply (network or server failure), kept for "Try again". */
  readonly rejectedFilter: PlanFilterQuery | null;
  /** The suggestion being applied, or null. */
  readonly applyingId: string | null;
  /** The task whose pin is being saved, or null. */
  readonly pinningTaskId: string | null;
  /** The message in the pin dialog. */
  readonly pinError: string | null;
  readonly applyError: ApplyError | null;
  /** The version asked for in the address is not in this project. */
  readonly versionMissing: boolean;
}

export const INITIAL_PLAN_STATE: PlanState = {
  loadStatus: 'idle',
  plan: null,
  editingTaskId: null,
  saving: false,
  fieldError: null,
  alert: null,
  filter: {},
  rejectedFilter: null,
  applyingId: null,
  pinningTaskId: null,
  pinError: null,
  applyError: null,
  versionMissing: false,
};

/** The state of a write that is not running: nothing saving, applying or pinned in flight. */
export const WRITE_IDLE: Partial<PlanState> = {
  saving: false,
  pinningTaskId: null,
  applyingId: null,
};

/** A write starts: a busy marker, and every message about the last write goes. */
export function writeStarted(busy: Partial<PlanState>): Partial<PlanState> {
  return {
    ...busy,
    saving: true,
    fieldError: null,
    pinError: null,
    applyError: null,
    alert: null,
    loadStatus: 'loaded',
  };
}

/** The 201 is the filtered view of the new version, for the filters that were sent with it. */
export function writeFinished(
  next: PlanVersion,
  sentFilter: PlanFilterQuery,
  done: Partial<PlanState>,
): Partial<PlanState> {
  return {
    ...done,
    plan: next,
    filter: { ...sentFilter },
    loadStatus: 'loaded',
    editingTaskId: null,
    saving: false,
  };
}

export function alertOf(failure: EstimateError): PlanAlert {
  const alert = { message: failure.message, detail: failure.detail, backToProjects: false };
  return failure.runInProgress === true ? { ...alert, runInProgress: true } : alert;
}

/** The two filter failures the plan shows above the table. */
export const FILTER_INVALID_ALERT: PlanAlert = {
  message: FILTER_INVALID_MESSAGE,
  detail: null,
  backToProjects: false,
};
export const FILTER_FAILED_ALERT: PlanAlert = {
  message: FILTER_FAILED_MESSAGE,
  detail: null,
  backToProjects: false,
};
