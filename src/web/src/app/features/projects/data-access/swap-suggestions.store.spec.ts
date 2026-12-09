import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import {
  type SwapSuggestion,
  type SwapSuggestionsRequest,
  type SwapSuggestionsResponse,
} from '../models/planning.model';
import { blueprint, RUN_ID } from '../testing/planning.testing';
import { BlueprintReviewStore } from './blueprint-review.store';
import { SwapSuggestionsStore } from './swap-suggestions.store';

const URL = `/api/projects/p1/planning-runs/${RUN_ID}/blueprint/swap-suggestions`;

function suggestion(technology: string, poolHolderCount = 2): SwapSuggestion {
  return { technology, skillName: technology, reason: `${technology} fits.`, poolHolderCount };
}

function response(
  suggestions: readonly SwapSuggestion[],
  remainingTurns = 5,
): SwapSuggestionsResponse {
  return { suggestions, remainingTurns, maxMessageCharacters: 500 };
}

describe('SwapSuggestionsStore', () => {
  let store: SwapSuggestionsStore;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        SwapSuggestionsStore,
        { provide: BlueprintReviewStore, useValue: { blueprint: signal(blueprint()) } },
        provideHttpClient(),
        provideHttpClientTesting(),
      ],
    });
    store = TestBed.inject(SwapSuggestionsStore);
    http = TestBed.inject(HttpTestingController);
    store.start('p1', 'Backend');
  });

  afterEach(() => {
    http.verify();
  });

  async function answer(
    message: string,
    reply: SwapSuggestionsResponse,
  ): Promise<SwapSuggestionsRequest> {
    const done = store.ask(message);
    const request = http.expectOne(URL);
    const body = request.request.body as SwapSuggestionsRequest;
    request.flush(reply);
    await done;
    return body;
  }

  async function fail(message: string, status: number, body: object): Promise<void> {
    const done = store.ask(message);
    http.expectOne(URL).flush(body, { status, statusText: 'Error' });
    await done;
  }

  it('starts empty', () => {
    expect(store.chat()).toEqual({
      entries: [],
      asking: false,
      remainingTurns: null,
      limitReached: false,
      messageError: null,
    });
  });

  it('shows the message and the suggestions the API answers with', async () => {
    const sent = await answer(
      ' lighter than Java ',
      response([suggestion('Go'), suggestion('Rust')]),
    );

    expect(sent).toEqual({ layer: 'Backend', message: 'lighter than Java', earlierTurns: [] });
    const { entries, remainingTurns, asking } = store.chat();
    expect(entries.map((entry) => entry.kind)).toEqual(['user', 'reply']);
    expect(entries[0]).toMatchObject({ text: 'lighter than Java' });
    expect(entries[1]).toMatchObject({ suggestions: [suggestion('Go'), suggestion('Rust')] });
    expect(remainingTurns).toBe(5);
    expect(asking).toBe(false);
  });

  it('allows an empty message', async () => {
    const sent = await answer('   ', response([suggestion('Go')]));

    expect(sent.message).toBe('');
  });

  it('is asking while the request is open and ignores a second ask', async () => {
    const done = store.ask('one');
    const second = store.ask('two');
    expect(store.chat().asking).toBe(true);

    http.expectOne(URL).flush(response([]));
    await Promise.all([done, second]);

    expect(store.chat().asking).toBe(false);
    expect(store.chat().entries).toHaveLength(2);
  });

  it('sends the answered turns without the counts when the user follows up', async () => {
    await answer('lighter', response([suggestion('Go', 3)]));

    const sent = await answer('on the JVM', response([suggestion('Kotlin', 0)]));

    expect(sent.earlierTurns).toEqual([
      {
        message: 'lighter',
        suggestions: [{ technology: 'Go', skillName: 'Go', reason: 'Go fits.' }],
      },
    ]);
  });

  it('shows an empty answer as a reply with no suggestions', async () => {
    await answer('x', response([]));

    expect(store.chat().entries[1]).toMatchObject({ kind: 'reply', suggestions: [] });
  });

  it('reaches the limit when no turns are left', async () => {
    await answer('x', response([suggestion('Go')], 0));

    expect(store.chat().limitReached).toBe(true);
  });

  it('does not ask once the limit is reached', async () => {
    await answer('x', response([suggestion('Go')], 0));

    await store.ask('more');

    expect(store.chat().entries).toHaveLength(2);
  });

  it('reaches the limit on a TooManyTurns answer and drops the unanswered message', async () => {
    await fail('x', 400, { title: 'Bad', status: 400, code: 'SwapSuggestions.TooManyTurns' });

    expect(store.chat().limitReached).toBe(true);
    expect(store.chat().entries).toEqual([]);
  });

  it('shows a refused message under the field and drops it from the log', async () => {
    await fail('x', 400, {
      title: 'Validation',
      status: 400,
      errors: { message: ['A message can have at most 500 characters.'] },
    });

    expect(store.chat().messageError).toBe('A message can have at most 500 characters.');
    expect(store.chat().entries).toEqual([]);
  });

  it('clears the field error on the next ask', async () => {
    await fail('x', 400, { title: 'V', status: 400, errors: { message: ['Too long.'] } });

    await answer('y', response([]));

    expect(store.chat().messageError).toBeNull();
  });

  it.each([
    [400, { title: 'Bad', status: 400 }, 'The conversation could not be sent', false],
    [404, { title: 'Gone', status: 404 }, 'no longer exists', false],
    [409, { title: 'Conflict', status: 409 }, 'no longer waiting for review', false],
    [
      503,
      { title: 'Off', status: 503, code: 'SwapSuggestions.LlmNotConfigured' },
      'not set up',
      false,
    ],
    [
      503,
      { title: 'Off', status: 503, code: 'SwapSuggestions.LlmUnavailable' },
      'did not answer',
      true,
    ],
    [
      503,
      { title: 'Off', status: 503, code: 'SwapSuggestions.InvalidModelResponse' },
      'could not be used',
      true,
    ],
  ])('shows status %s as an error entry', async (status, body, text, retryable) => {
    await fail('x', status, body);

    const last = store.chat().entries.at(-1);
    expect(last).toMatchObject({ kind: 'error', retryable });
    expect(last?.kind === 'error' ? last.message : '').toContain(text);
  });

  it('shows a network failure as a retryable error entry', async () => {
    const done = store.ask('x');
    http.expectOne(URL).error(new ProgressEvent('error'));
    await done;

    expect(store.chat().entries.at(-1)).toMatchObject({ kind: 'error', retryable: true });
  });

  it('retries the same message without a second user line', async () => {
    await fail('lighter', 503, {
      title: 'Off',
      status: 503,
      code: 'SwapSuggestions.LlmUnavailable',
    });

    const done = store.retry();
    const request = http.expectOne(URL);
    expect((request.request.body as SwapSuggestionsRequest).message).toBe('lighter');
    request.flush(response([suggestion('Go')]));
    await done;

    expect(store.chat().entries.map((entry) => entry.kind)).toEqual(['user', 'reply']);
  });

  it('does nothing on retry when nothing failed', async () => {
    await store.retry();

    expect(store.chat().entries).toEqual([]);
  });

  it('removes the old error when the user asks again', async () => {
    await fail('x', 503, { title: 'Off', status: 503, code: 'SwapSuggestions.LlmUnavailable' });

    await answer('y', response([]));

    expect(store.chat().entries.map((entry) => entry.kind)).toEqual(['user', 'user', 'reply']);
  });

  it('forgets the conversation on reset and cancels the request on its way', async () => {
    await answer('x', response([suggestion('Go')]));
    const pending = store.ask('y');
    const request = http.expectOne(URL);

    store.reset();
    await pending;

    expect(request.cancelled).toBe(true);
    expect(store.chat().entries).toEqual([]);
    expect(store.chat().asking).toBe(false);
    expect(store.chat().remainingTurns).toBeNull();
  });

  it('starts a new conversation without the earlier turns', async () => {
    await answer('x', response([suggestion('Go')]));

    store.start('p1', 'Frontend');
    const sent = await answer('y', response([]));

    expect(sent).toEqual({ layer: 'Frontend', message: 'y', earlierTurns: [] });
  });
});
