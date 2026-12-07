import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { FakeEventSources } from '../testing/fake-event-source.testing';
import {
  agentText,
  notRequestedCommentary,
  planVersion,
  readyCommentary,
  VERSION_ID,
} from '../testing/planning.testing';
import { PROJECT_ID } from '../testing/projects.testing';
import { DocumentAnnouncer } from './document-announcer.store';
import { EVENT_SOURCE_FACTORY } from './document-events.service';
import { PlanCommentaryStore } from './plan-commentary.store';
import { COMMENTARY_UNAVAILABLE_ANNOUNCEMENT } from './plan-messages';
import { PlanStore } from './plan.store';

const VERSIONS_URL = `/api/projects/${PROJECT_ID}/plan-versions`;
const LATEST_URL = `${VERSIONS_URL}/latest`;
const COMMENTARY_URL = `${VERSIONS_URL}/${VERSION_ID}/commentary`;

describe('PlanCommentaryStore', () => {
  let store: PlanCommentaryStore;
  let plan: PlanStore;
  let http: HttpTestingController;
  let announcer: DocumentAnnouncer;
  let sources: FakeEventSources;

  beforeEach(() => {
    sources = new FakeEventSources();
    TestBed.configureTestingModule({
      providers: [
        PlanStore,
        PlanCommentaryStore,
        DocumentAnnouncer,
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: EVENT_SOURCE_FACTORY, useValue: sources.factory },
      ],
    });
    store = TestBed.inject(PlanCommentaryStore);
    plan = TestBed.inject(PlanStore);
    http = TestBed.inject(HttpTestingController);
    announcer = TestBed.inject(DocumentAnnouncer);
  });

  afterEach(() => {
    http.verify();
  });

  async function loaded(commentary = notRequestedCommentary()): Promise<void> {
    const loading = plan.loadLatest(PROJECT_ID);
    http.expectOne(LATEST_URL).flush(planVersion({ commentary }));
    await loading;
  }

  describe('draft explanations', () => {
    const draftLine = (line: number, text: string): ReturnType<typeof agentText> =>
      agentText({ stage: '', agentName: 'ResourceMatcher', line, text });

    it('opens the draft stream for the version before the request and shows its lines', async () => {
      await loaded();

      const asking = store.requestForVersionOnScreen(PROJECT_ID);
      expect(sources.last().url).toBe(`${COMMENTARY_URL}/events`);
      sources.last().emitAgentText(draftLine(1, 'T1 went to Ana'));
      sources.last().emitAgentText(draftLine(2, 'T2 went to Bo'));
      sources.last().emitAgentText(draftLine(1, 'T1 went to Ana, who knows Angular'));

      expect(store.draftLines()).toEqual(['T1 went to Ana, who knows Angular', 'T2 went to Bo']);
      http.expectOne(COMMENTARY_URL).flush(readyCommentary());
      await asking;
    });

    it('replaces the draft with the verified answer and closes the stream', async () => {
      await loaded();
      const asking = store.requestForVersionOnScreen(PROJECT_ID);
      sources.last().emitAgentText(draftLine(1, 'A rejected line'));

      http.expectOne(COMMENTARY_URL).flush(readyCommentary());
      await asking;

      expect(store.draftLines()).toEqual([]);
      expect(store.viewState()).toBe('ready');
      expect(sources.last().closed).toBe(true);
    });

    it('clears the draft and closes the stream when the request fails', async () => {
      await loaded();
      const asking = store.requestForVersionOnScreen(PROJECT_ID);
      sources.last().emitAgentText(draftLine(1, 'Half a thought'));

      http
        .expectOne(COMMENTARY_URL)
        .flush(
          { title: 'Unavailable', status: 503, code: 'Plans.CommentaryLlmUnavailable' },
          { status: 503, statusText: 'Unavailable' },
        );
      await asking;

      expect(store.draftLines()).toEqual([]);
      expect(store.viewState()).toBe('unavailable');
      expect(sources.last().closed).toBe(true);
    });

    it('starts a retry with an empty draft', async () => {
      await loaded();
      const asking = store.requestForVersionOnScreen(PROJECT_ID);
      sources.last().emitAgentText(draftLine(1, 'Old'));
      http.expectOne(COMMENTARY_URL).flush(null, { status: 503, statusText: 'Unavailable' });
      await asking;

      const again = store.retry(PROJECT_ID);

      expect(store.draftLines()).toEqual([]);
      http.expectOne(COMMENTARY_URL).flush(readyCommentary());
      await again;
    });
  });

  it('does nothing without a plan', async () => {
    await store.requestForVersionOnScreen(PROJECT_ID);

    expect(store.viewState()).toBe('idle');
  });

  it('asks once for the version on screen and shows the answer', async () => {
    await loaded();

    const asking = store.requestForVersionOnScreen(PROJECT_ID);
    expect(store.viewState()).toBe('loading');
    http.expectOne(COMMENTARY_URL).flush(readyCommentary());
    await asking;
    await store.requestForVersionOnScreen(PROJECT_ID);

    expect(store.viewState()).toBe('ready');
    expect(store.commentary()?.suggestions).toHaveLength(1);
    expect(store.suggestionViews()).toHaveLength(1);
    expect(store.rejectedViews()).toHaveLength(1);
    expect(announcer.message()).toContain('1');
  });

  it('does not ask when the version came with its commentary', async () => {
    await loaded(readyCommentary());

    await store.requestForVersionOnScreen(PROJECT_ID);

    expect(store.viewState()).toBe('ready');
  });

  it('says not configured, without a way to retry, when the model is not set up', async () => {
    await loaded();

    const asking = store.requestForVersionOnScreen(PROJECT_ID);
    http
      .expectOne(COMMENTARY_URL)
      .flush(
        { title: 'Not configured', status: 503, code: 'Plans.CommentaryLlmNotConfigured' },
        { status: 503, statusText: 'Unavailable' },
      );
    await asking;

    expect(store.viewState()).toBe('unavailable');
    expect(store.unavailableReason()).toBe('NotConfigured');
    expect(announcer.message()).toBe(COMMENTARY_UNAVAILABLE_ANNOUNCEMENT);
  });

  it('says failed for any other failure, and asks again on retry', async () => {
    await loaded();

    const asking = store.requestForVersionOnScreen(PROJECT_ID);
    http
      .expectOne(COMMENTARY_URL)
      .flush(
        { title: 'Invalid', status: 503, code: 'Plans.CommentaryInvalid' },
        { status: 503, statusText: 'Unavailable' },
      );
    await asking;
    expect(store.unavailableReason()).toBe('Failed');

    const retrying = store.retry(PROJECT_ID);
    http.expectOne(COMMENTARY_URL).flush(readyCommentary());
    await retrying;

    expect(store.viewState()).toBe('ready');
    expect(store.unavailableReason()).toBeNull();
  });

  it('reads the latest plan when the version is gone', async () => {
    await loaded();

    const asking = store.requestForVersionOnScreen(PROJECT_ID);
    http
      .expectOne(COMMENTARY_URL)
      .flush({ title: 'Gone', status: 404 }, { status: 404, statusText: 'Not Found' });
    await Promise.resolve();
    http.expectOne(LATEST_URL).flush(planVersion({ number: 2, versionId: 'newer' }));
    await asking;

    expect(plan.plan()?.number).toBe(2);
    expect(store.viewState()).toBe('idle');
  });

  it('keeps the suggestions open until closed, and the rejected list closed per version', async () => {
    await loaded(readyCommentary());

    expect(store.isSuggestionsExpanded(PROJECT_ID)).toBe(true);
    store.setSuggestionsExpanded(PROJECT_ID, false);
    expect(store.isSuggestionsExpanded(PROJECT_ID)).toBe(false);
    expect(store.isSuggestionsExpanded('another-project')).toBe(true);
    store.setSuggestionsExpanded(PROJECT_ID, true);
    expect(store.isSuggestionsExpanded(PROJECT_ID)).toBe(true);

    expect(store.rejectedExpanded()).toBe(false);
    store.setRejectedExpanded(true);
    expect(store.rejectedExpanded()).toBe(true);
    store.setRejectedExpanded(false);
    expect(store.rejectedExpanded()).toBe(false);
  });

  it('forgets the request and the open list on reset', async () => {
    await loaded();
    const asking = store.requestForVersionOnScreen(PROJECT_ID);
    http.expectOne(COMMENTARY_URL).flush(readyCommentary());
    await asking;
    store.setRejectedExpanded(true);

    store.reset();

    expect(store.viewState()).toBe('idle');
    expect(store.rejectedExpanded()).toBe(false);
  });

  it('sends no commentary request for an older version', async () => {
    const loading = plan.loadLatest(PROJECT_ID);
    http.expectOne(LATEST_URL).flush(planVersion({ isCurrent: false }));
    await loading;

    await store.requestForVersionOnScreen(PROJECT_ID);

    http.expectNone(COMMENTARY_URL);
  });
});
