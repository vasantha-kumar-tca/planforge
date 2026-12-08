import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { type AgentText, type ExternalCall, type PlanningRun } from '../models/planning.model';
import { AGENT_TEXT_EVENT, parseAgentText } from './agent-text';
import { EXTERNAL_CALL_EVENT, parseExternalCall } from './external-call';
import { EVENT_SOURCE_FACTORY, MAX_RECONNECT_FAILURES } from './document-events.service';

/** The `readyState` of an event source the browser will not reconnect. */
const EVENT_SOURCE_CLOSED = 2;

const PROGRESS_EVENT = 'progress';
const ERROR_EVENT = 'error';

/**
 * What a run stream reports: the run as the API saved it, a line of an agent's draft text, a call an
 * agent makes to an external tool, or that the connection dropped.
 */
export type PlanningStreamEvent =
  | { readonly kind: 'run'; readonly run: PlanningRun }
  | { readonly kind: 'agent-text'; readonly text: AgentText }
  | { readonly kind: 'external-call'; readonly call: ExternalCall }
  | { readonly kind: 'reconnecting' };

/** The live stream could not be kept open, so the run may still be going. */
export class PlanningStreamLostError extends Error {
  constructor() {
    super('The live planning stream was lost.');
    this.name = 'PlanningStreamLostError';
  }
}

function isPlanningRun(value: unknown): value is PlanningRun {
  return (
    typeof value === 'object' &&
    value !== null &&
    'runId' in value &&
    typeof value.runId === 'string' &&
    'status' in value &&
    typeof value.status === 'string' &&
    'stage' in value &&
    typeof value.stage === 'string'
  );
}

function parseRun(data: string): PlanningRun | null {
  try {
    const parsed: unknown = JSON.parse(data);
    return isPlanningRun(parsed) ? parsed : null;
  } catch {
    return null;
  }
}

/**
 * Wraps the server-sent events of one planning run as an Observable. The API sends the saved
 * state first, then every change, and closes after a state that waits for the user or ends the
 * run. So this completes after any event whose status is not Running; to follow the run after a
 * decision or a retry, watch it again. It errors with {@link PlanningStreamLostError} when the
 * stream cannot be kept open and closes the connection when the subscriber goes away.
 */
@Injectable({ providedIn: 'root' })
export class PlanningEventsService {
  private readonly createSource = inject(EVENT_SOURCE_FACTORY);

  watch(projectId: string, runId: string): Observable<PlanningStreamEvent> {
    const url = `/api/projects/${projectId}/planning-runs/${runId}/events`;
    return new Observable<PlanningStreamEvent>((subscriber) => {
      const source = this.createSource(url);
      let consecutiveFailures = 0;
      source.addEventListener(PROGRESS_EVENT, (message) => {
        consecutiveFailures = 0;
        const run = parseRun(message.data);
        if (run === null) {
          return;
        }
        subscriber.next({ kind: 'run', run });
        if (run.status !== 'Running') {
          subscriber.complete();
        }
      });
      source.addEventListener(AGENT_TEXT_EVENT, (message) => {
        consecutiveFailures = 0;
        const text = parseAgentText(message.data);
        if (text !== null) {
          subscriber.next({ kind: 'agent-text', text });
        }
      });
      source.addEventListener(EXTERNAL_CALL_EVENT, (message) => {
        consecutiveFailures = 0;
        const call = parseExternalCall(message.data);
        if (call !== null) {
          subscriber.next({ kind: 'external-call', call });
        }
      });
      source.addEventListener(ERROR_EVENT, () => {
        consecutiveFailures += 1;
        if (
          source.readyState === EVENT_SOURCE_CLOSED ||
          consecutiveFailures >= MAX_RECONNECT_FAILURES
        ) {
          subscriber.error(new PlanningStreamLostError());
        } else {
          subscriber.next({ kind: 'reconnecting' });
        }
      });
      return () => {
        source.close();
      };
    });
  }
}
