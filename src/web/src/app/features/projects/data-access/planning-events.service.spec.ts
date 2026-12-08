import { TestBed } from '@angular/core/testing';
import { FakeEventSources } from '../testing/fake-event-source.testing';
import { agentText, externalCall, planningRun } from '../testing/planning.testing';
import { EVENT_SOURCE_FACTORY, MAX_RECONNECT_FAILURES } from './document-events.service';
import {
  PlanningEventsService,
  PlanningStreamLostError,
  type PlanningStreamEvent,
} from './planning-events.service';

describe('PlanningEventsService', () => {
  let sources: FakeEventSources;
  let service: PlanningEventsService;
  let received: PlanningStreamEvent[];
  let completed: boolean;
  let failure: unknown;

  function watch(): void {
    service.watch('p1', 'r1').subscribe({
      next: (event) => received.push(event),
      complete: () => {
        completed = true;
      },
      error: (error: unknown) => {
        failure = error;
      },
    });
  }

  function emit(run = planningRun()): void {
    sources.last().emitRaw(JSON.stringify(run));
  }

  beforeEach(() => {
    sources = new FakeEventSources();
    TestBed.configureTestingModule({
      providers: [{ provide: EVENT_SOURCE_FACTORY, useValue: sources.factory }],
    });
    service = TestBed.inject(PlanningEventsService);
    received = [];
    completed = false;
    failure = null;
  });

  it('opens the run events URL', () => {
    watch();

    expect(sources.last().url).toBe('/api/projects/p1/planning-runs/r1/events');
  });

  it('passes each run state on and stays open while the run is Running', () => {
    watch();

    emit(planningRun({ chunksAnalysed: 4 }));

    expect(received).toEqual([{ kind: 'run', run: planningRun({ chunksAnalysed: 4 }) }]);
    expect(completed).toBe(false);
  });

  it.each(['AwaitingBlueprintReview', 'BlueprintApproved', 'Failed', 'Completed'] as const)(
    'completes and closes after a %s state',
    (status) => {
      watch();

      emit(planningRun({ status }));

      expect(received).toHaveLength(1);
      expect(completed).toBe(true);
      expect(sources.last().closed).toBe(true);
    },
  );

  it('passes an external call on without ending the stream', () => {
    watch();

    sources.last().emitExternalCall(externalCall());

    expect(received).toEqual([{ kind: 'external-call', call: externalCall() }]);
    expect(completed).toBe(false);
  });

  it('ignores an external call it cannot read', () => {
    watch();

    sources.last().emitExternalCall('{"callNumber":"x"}');

    expect(received).toEqual([]);
  });

  it('passes agent text on without ending the stream', () => {
    watch();

    sources.last().emitAgentText(agentText());

    expect(received).toEqual([{ kind: 'agent-text', text: agentText() }]);
    expect(completed).toBe(false);
  });

  it('ignores malformed agent text', () => {
    watch();

    sources.last().emitAgentText('not json');
    sources.last().emitAgentText('{"line":0}');

    expect(received).toEqual([]);
  });

  it('ignores data that is not a run', () => {
    watch();

    sources.last().emitRaw('not json');
    sources.last().emitRaw('{"status":"Running"}');

    expect(received).toEqual([]);
  });

  it('reports a dropped connection that the browser retries as reconnecting', () => {
    watch();

    sources.last().emitError();

    expect(received).toEqual([{ kind: 'reconnecting' }]);
    expect(failure).toBeNull();
  });

  it('gives up after the maximum number of failures in a row', () => {
    watch();

    for (let attempt = 0; attempt < MAX_RECONNECT_FAILURES; attempt++) {
      sources.last().emitError();
    }

    expect(failure).toBeInstanceOf(PlanningStreamLostError);
  });

  it('counts failures again after an event arrives', () => {
    watch();

    for (let attempt = 0; attempt < MAX_RECONNECT_FAILURES - 1; attempt++) {
      sources.last().emitError();
    }
    emit();
    sources.last().emitError();

    expect(failure).toBeNull();
  });

  it('gives up at once when the browser will not reconnect', () => {
    watch();

    sources.last().emitError(true);

    expect(failure).toBeInstanceOf(PlanningStreamLostError);
  });

  it('closes the connection when the subscriber leaves', () => {
    const subscription = service.watch('p1', 'r1').subscribe();

    subscription.unsubscribe();

    expect(sources.last().closed).toBe(true);
  });
});
