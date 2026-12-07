import { TestBed } from '@angular/core/testing';
import { FakeEventSources } from '../testing/fake-event-source.testing';
import { agentText } from '../testing/planning.testing';
import { CommentaryEventsService } from './commentary-events.service';
import { EVENT_SOURCE_FACTORY, MAX_RECONNECT_FAILURES } from './document-events.service';
import { type AgentText } from '../models/planning.model';

describe('CommentaryEventsService', () => {
  let sources: FakeEventSources;
  let service: CommentaryEventsService;
  let received: AgentText[];
  let completed: boolean;

  beforeEach(() => {
    sources = new FakeEventSources();
    TestBed.configureTestingModule({
      providers: [{ provide: EVENT_SOURCE_FACTORY, useValue: sources.factory }],
    });
    service = TestBed.inject(CommentaryEventsService);
    received = [];
    completed = false;
  });

  function watch(): void {
    service.watch('p1', 'v1').subscribe({
      next: (text) => received.push(text),
      complete: () => {
        completed = true;
      },
    });
  }

  it('opens the commentary events URL', () => {
    watch();

    expect(sources.last().url).toBe('/api/projects/p1/plan-versions/v1/commentary/events');
  });

  it('passes draft lines on and stays open', () => {
    watch();

    sources.last().emitAgentText(agentText({ stage: '', agentName: 'ResourceMatcher' }));

    expect(received).toEqual([agentText({ stage: '', agentName: 'ResourceMatcher' })]);
    expect(completed).toBe(false);
  });

  it('ignores malformed data', () => {
    watch();

    sources.last().emitAgentText('not json');
    sources.last().emitAgentText('{"text":1}');

    expect(received).toEqual([]);
  });

  it('ends quietly when the browser will not reconnect', () => {
    watch();

    sources.last().emitError(true);

    expect(completed).toBe(true);
  });

  it('ends quietly after the maximum number of failures in a row', () => {
    watch();

    for (let attempt = 0; attempt < MAX_RECONNECT_FAILURES; attempt++) {
      sources.last().emitError();
    }

    expect(completed).toBe(true);
  });

  it('closes the connection when the subscriber leaves', () => {
    const subscription = service.watch('p1', 'v1').subscribe();

    subscription.unsubscribe();

    expect(sources.last().closed).toBe(true);
  });
});
