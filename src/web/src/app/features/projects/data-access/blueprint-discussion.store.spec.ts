import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import {
  type BlueprintDiscussionLimits,
  type BlueprintDiscussionRequest,
  type BlueprintDiscussionResponse,
  type ChoiceSwap,
  type ProposedBlueprintChange,
  type TechBlueprint,
} from '../models/planning.model';
import { type BlueprintChatView } from './blueprint-discussion.store';
import { blueprint, RUN_ID } from '../testing/planning.testing';
import { BlueprintDiscussionStore } from './blueprint-discussion.store';
import { BlueprintReviewStore } from './blueprint-review.store';

const LIMITS = { maxTurns: 3, maxMessageCharacters: 300 };
function withLimits(limits: BlueprintDiscussionLimits | null): TechBlueprint {
  return blueprint(undefined, { discussionLimits: limits });
}

const URL = `/api/projects/p1/planning-runs/${RUN_ID}/blueprint/discussion`;

function change(technology: string, layer = 'Hosting'): ProposedBlueprintChange {
  return {
    layer,
    currentTechnology: 'Kubernetes',
    technology,
    skillName: technology,
    reason: `${technology} fits.`,
    poolHolderCount: 3,
    originIfAccepted: 'PoolAligned',
    potentialGap: false,
  };
}

function response(
  changes: readonly ProposedBlueprintChange[] = [],
  remainingTurns = 2,
): BlueprintDiscussionResponse {
  return {
    answer: 'Because.',
    proposedChanges: changes,
    mandatedLayersLeftOut: ['Backend'],
    remainingTurns,
    maxMessageCharacters: 300,
  };
}

function swap(technology: string, layer = 'Hosting'): ChoiceSwap {
  return { layer, technology, skillName: technology, mandatedSwapConfirmed: false };
}

describe('BlueprintDiscussionStore', () => {
  let store: BlueprintDiscussionStore;
  let http: HttpTestingController;
  const currentBlueprint = signal(withLimits(LIMITS));
  const swaps = signal<readonly ChoiceSwap[]>([]);
  const swapChoice = vi.fn<(swap: ChoiceSwap) => void>();
  const undoSwap = vi.fn<(layer: string) => void>();

  beforeEach(() => {
    currentBlueprint.set(withLimits(LIMITS));
    swaps.set([]);
    swapChoice.mockClear();
    undoSwap.mockClear();
    TestBed.configureTestingModule({
      providers: [
        BlueprintDiscussionStore,
        {
          provide: BlueprintReviewStore,
          useValue: { blueprint: currentBlueprint, swaps, swapChoice, undoSwap },
        },
        provideHttpClient(),
        provideHttpClientTesting(),
      ],
    });
    store = TestBed.inject(BlueprintDiscussionStore);
    http = TestBed.inject(HttpTestingController);
    store.open('p1');
    TestBed.tick();
  });

  afterEach(() => {
    http.verify();
  });

  function chat(): BlueprintChatView {
    const view = store.chat();
    if (view === null) {
      throw new Error('The discussion has no chat.');
    }
    return view;
  }

  async function answer(
    message: string,
    reply: BlueprintDiscussionResponse,
  ): Promise<BlueprintDiscussionRequest> {
    const done = store.ask(message);
    const request = http.expectOne(URL);
    const body = request.request.body as BlueprintDiscussionRequest;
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
    expect(chat()).toEqual({
      entries: [],
      asking: false,
      remainingTurns: 3,
      turnsFromServer: false,
      limitReached: false,
      maxMessageCharacters: 300,
      messageError: null,
    });
  });

  it('refuses a message over the limit of the blueprint before any call', async () => {
    await store.ask('x'.repeat(301));

    expect(chat().entries).toEqual([]);
    expect(chat().messageError).toBe('Write a message of up to 300 characters.');
  });

  it('uses the limit the API reports from the next message on', async () => {
    await answer('first', { ...response(), maxMessageCharacters: 20 });

    expect(chat().maxMessageCharacters).toBe(20);
    await store.ask('x'.repeat(21));

    expect(chat().entries).toHaveLength(2);
    expect(chat().messageError).toBe('Write a message of up to 20 characters.');
  });

  it('shows the message, the answer and the changes the API answers with', async () => {
    const sent = await answer(' Why? ', response([change('Azure')]));

    expect(sent).toEqual({ message: 'Why?', pendingSwaps: [], earlierTurns: [] });
    const { entries, remainingTurns, turnsFromServer, asking } = chat();
    expect(entries.map((entry) => entry.kind)).toEqual(['user', 'reply']);
    expect(entries[0]).toMatchObject({ text: 'Why?' });
    expect(entries[1]).toMatchObject({
      answer: 'Because.',
      changes: [{ change: change('Azure'), accepted: false }],
      mandatedLayersLeftOut: ['Backend'],
    });
    expect(remainingTurns).toBe(2);
    expect(turnsFromServer).toBe(true);
    expect(asking).toBe(false);
  });

  it('does not send an empty message', async () => {
    await store.ask('   ');

    expect(chat().entries).toEqual([]);
  });

  it('is asking while the request is open and ignores a second ask', async () => {
    const done = store.ask('one');
    const second = store.ask('two');
    expect(chat().asking).toBe(true);

    http.expectOne(URL).flush(response());
    await Promise.all([done, second]);

    expect(chat().entries).toHaveLength(2);
  });

  it('sends the draft swaps without the confirmation flag', async () => {
    swaps.set([{ ...swap('Go', 'Backend'), mandatedSwapConfirmed: true }]);

    const sent = await answer('x', response());

    expect(sent.pendingSwaps).toEqual([{ layer: 'Backend', technology: 'Go', skillName: 'Go' }]);
  });

  it('sends the answered turns when the user follows up', async () => {
    await answer('first', response([change('Azure')]));

    const sent = await answer('second', response());

    expect(sent.earlierTurns).toEqual([
      {
        message: 'first',
        answer: 'Because.',
        proposedChanges: [
          { layer: 'Hosting', technology: 'Azure', skillName: 'Azure', reason: 'Azure fits.' },
        ],
      },
    ]);
  });

  it('marks a change as accepted while the draft holds that swap, and not after Undo', async () => {
    await answer('x', response([change('Azure')]));

    swaps.set([swap('Azure')]);
    expect(acceptedFlags()).toEqual([true]);

    swaps.set([]);
    expect(acceptedFlags()).toEqual([false]);
  });

  it('does not mark a change accepted when the swap names another technology or skill', async () => {
    await answer('x', response([change('Azure')]));

    swaps.set([swap('Heroku')]);
    expect(acceptedFlags()).toEqual([false]);

    swaps.set([{ ...swap('Azure'), skillName: 'Cloud' }]);
    expect(acceptedFlags()).toEqual([false]);
  });

  it('reaches the limit when no turns are left and does not ask again', async () => {
    await answer('x', response([], 0));

    await store.ask('more');

    expect(chat().limitReached).toBe(true);
    expect(chat().entries).toHaveLength(2);
  });

  it('reaches the limit on a TooManyTurns answer and drops the unanswered message', async () => {
    await fail('x', 400, { title: 'Bad', status: 400, code: 'BlueprintDiscussion.TooManyTurns' });

    expect(chat().limitReached).toBe(true);
    expect(chat().entries).toEqual([]);
  });

  it('shows a refused message under the field and drops it from the log', async () => {
    await fail('x', 400, {
      title: 'Validation',
      status: 400,
      errors: { message: ['A message can have at most 500 characters.'] },
    });

    expect(chat().messageError).toBe('A message can have at most 500 characters.');
    expect(chat().entries).toEqual([]);
  });

  it('clears the field error on the next ask', async () => {
    await fail('x', 400, { title: 'V', status: 400, errors: { message: ['Too long.'] } });

    await answer('y', response());

    expect(chat().messageError).toBeNull();
  });

  it.each([
    [400, { title: 'Bad', status: 400 }, 'Start a new conversation', 'startOver'],
    [404, { title: 'Gone', status: 404 }, 'no longer exists', 'none'],
    [409, { title: 'Conflict', status: 409 }, 'no longer waiting for review', 'none'],
    [
      503,
      { title: 'Off', status: 503, code: 'BlueprintDiscussion.LlmNotConfigured' },
      'not set up',
      'none',
    ],
    [
      503,
      { title: 'Off', status: 503, code: 'BlueprintDiscussion.LlmUnavailable' },
      'did not answer',
      'retry',
    ],
    [
      503,
      { title: 'Off', status: 503, code: 'BlueprintDiscussion.InvalidModelResponse' },
      'could not be used',
      'retry',
    ],
  ])('shows status %s as an error entry', async (status, body, text, action) => {
    await fail('x', status, body);

    const last = chat().entries.at(-1);
    expect(last).toMatchObject({ kind: 'error', action });
    expect(last?.kind === 'error' ? last.message : '').toContain(text);
  });

  it('shows a network failure as a retryable error entry', async () => {
    const done = store.ask('x');
    http.expectOne(URL).error(new ProgressEvent('error'));
    await done;

    expect(chat().entries.at(-1)).toMatchObject({ kind: 'error', action: 'retry' });
  });

  it('retries the same message without a second user line, sending the current swaps', async () => {
    await fail('why', 503, {
      title: 'Off',
      status: 503,
      code: 'BlueprintDiscussion.LlmUnavailable',
    });
    swaps.set([swap('Go', 'Backend')]);

    const done = store.retry();
    const request = http.expectOne(URL);
    const body = request.request.body as BlueprintDiscussionRequest;
    request.flush(response());
    await done;

    expect(body.message).toBe('why');
    expect(body.pendingSwaps).toHaveLength(1);
    expect(chat().entries.map((entry) => entry.kind)).toEqual(['user', 'reply']);
  });

  it('excludes error entries from the history', async () => {
    await fail('x', 503, { title: 'Off', status: 503, code: 'BlueprintDiscussion.LlmUnavailable' });
    await answer('y', response());

    const sent = await answer('z', response());

    expect(sent.earlierTurns.map((turn) => turn.message)).toEqual(['y']);
  });

  it('does nothing on retry when nothing failed', async () => {
    await store.retry();

    expect(chat().entries).toEqual([]);
  });

  it('removes the old error when the user asks again', async () => {
    await fail('x', 503, { title: 'Off', status: 503, code: 'BlueprintDiscussion.LlmUnavailable' });

    await answer('y', response());

    expect(chat().entries.map((entry) => entry.kind)).toEqual(['user', 'user', 'reply']);
  });

  it('keeps the conversation when the dialog is opened again', async () => {
    await answer('x', response());

    store.open('p1');

    expect(chat().entries).toHaveLength(2);
  });

  it('cancels the request on its way and removes the unanswered message', async () => {
    await answer('x', response());
    const pending = store.ask('y');
    const request = http.expectOne(URL);

    store.cancel();
    await pending;

    expect(request.cancelled).toBe(true);
    expect(chat().asking).toBe(false);
    expect(chat().entries.map((entry) => entry.kind)).toEqual(['user', 'reply']);
  });

  it('does nothing on cancel when no question is open', async () => {
    await answer('x', response());

    store.cancel();

    expect(chat().entries).toHaveLength(2);
  });

  it('restores the limits of the blueprint on reset, not a constant', async () => {
    await answer('x', { ...response([], 1), maxMessageCharacters: 20 });

    store.reset();

    expect(chat().remainingTurns).toBe(3);
    expect(chat().maxMessageCharacters).toBe(300);
  });

  it('is unavailable without a chat when the blueprint has no limits', async () => {
    currentBlueprint.set(withLimits(null));
    TestBed.tick();

    store.open('p1');
    await store.ask('Why?');

    expect(store.available()).toBe(false);
    expect(store.chat()).toBeNull();
    expect(store.isOpen()).toBe(false);
  });

  it('reads a payload without the limits field as unavailable', () => {
    const { discussionLimits, ...withoutField } = withLimits(LIMITS);
    expect(discussionLimits).toBe(LIMITS);
    currentBlueprint.set(withoutField);
    TestBed.tick();

    store.open('p1');

    expect(store.available()).toBe(false);
    expect(store.chat()).toBeNull();
    expect(store.isOpen()).toBe(false);
  });

  it('closes an open dialog when a new blueprint has no limits', () => {
    store.open('p1');
    expect(store.isOpen()).toBe(true);

    currentBlueprint.set(withLimits(null));
    TestBed.tick();

    expect(store.isOpen()).toBe(false);
  });

  it('forgets the conversation on reset and cancels the request on its way', async () => {
    await answer('x', response());
    const pending = store.ask('y');
    const request = http.expectOne(URL);

    store.reset();
    await pending;

    expect(request.cancelled).toBe(true);
    expect(chat()).toEqual({
      entries: [],
      asking: false,
      remainingTurns: 3,
      turnsFromServer: false,
      limitReached: false,
      maxMessageCharacters: 300,
      messageError: null,
    });
  });

  it('starts again when another blueprint arrives', async () => {
    await answer('x', response());

    currentBlueprint.set(withLimits(LIMITS));
    TestBed.tick();

    expect(chat().entries).toEqual([]);
  });

  it('is open from open() until close(), and close() keeps the conversation', async () => {
    expect(store.isOpen()).toBe(true);
    await answer('x', response());

    store.close();

    expect(store.isOpen()).toBe(false);
    expect(chat().entries).toHaveLength(2);
    store.open('p1');
    expect(store.isOpen()).toBe(true);
  });

  it('cancels a question on its way when the dialog closes', async () => {
    const done = store.ask('x');
    http.expectOne(URL);

    store.close();
    await done;

    expect(chat().entries).toEqual([]);
    expect(chat().asking).toBe(false);
  });

  it('accepts a change as an ordinary swap that needs no Mandated confirmation', () => {
    store.accept(change('Azure'));

    expect(swapChoice).toHaveBeenCalledExactlyOnceWith(swap('Azure'));
  });

  it('undoes the swap of a layer', () => {
    store.undo('Hosting');

    expect(undoSwap).toHaveBeenCalledExactlyOnceWith('Hosting');
  });

  function acceptedFlags(): boolean[] {
    const reply = chat().entries.find((entry) => entry.kind === 'reply');
    return reply?.kind === 'reply' ? reply.changes.map((item) => item.accepted) : [];
  }
});
