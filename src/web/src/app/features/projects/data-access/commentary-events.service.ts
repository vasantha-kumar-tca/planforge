import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { type AgentText } from '../models/planning.model';
import { AGENT_TEXT_EVENT, parseAgentText } from './agent-text';
import { EVENT_SOURCE_FACTORY, MAX_RECONNECT_FAILURES } from './document-events.service';

/** The `readyState` of an event source the browser will not reconnect. */
const EVENT_SOURCE_CLOSED = 2;

const ERROR_EVENT = 'error';

/**
 * Wraps the draft text the Resource Matcher writes for one plan version as an Observable. The API
 * never closes this stream, so it does not complete on its own: the caller unsubscribes when the
 * commentary request settles. The draft is a courtesy, so a stream that cannot be kept open (for
 * example 404 for a version that moved on) just ends without an error; the request still decides.
 */
@Injectable({ providedIn: 'root' })
export class CommentaryEventsService {
  private readonly createSource = inject(EVENT_SOURCE_FACTORY);

  watch(projectId: string, versionId: string): Observable<AgentText> {
    const url = `/api/projects/${projectId}/plan-versions/${versionId}/commentary/events`;
    return new Observable<AgentText>((subscriber) => {
      const source = this.createSource(url);
      let consecutiveFailures = 0;
      source.addEventListener(AGENT_TEXT_EVENT, (message) => {
        consecutiveFailures = 0;
        const text = parseAgentText(message.data);
        if (text !== null) {
          subscriber.next(text);
        }
      });
      source.addEventListener(ERROR_EVENT, () => {
        consecutiveFailures += 1;
        if (
          source.readyState === EVENT_SOURCE_CLOSED ||
          consecutiveFailures >= MAX_RECONNECT_FAILURES
        ) {
          subscriber.complete();
        }
      });
      return () => {
        source.close();
      };
    });
  }
}
