import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { requireElement } from '../../../../shared/ui/testing/dom.testing';
import { type SwapChatView } from '../../data-access/swap-suggestions.store';
import { type SwapSuggestion } from '../../models/planning.model';
import { swapChatView } from '../../testing/swap-chat.testing';
import { SwapSuggestionChatComponent } from './swap-suggestion-chat.component';

const GO: SwapSuggestion = {
  technology: 'Go',
  skillName: 'Golang',
  reason: 'Small runtime.',
  poolHolderCount: 2,
};
const KOTLIN: SwapSuggestion = {
  technology: 'Kotlin',
  skillName: 'Kotlin',
  reason: 'Runs on the JVM.',
  poolHolderCount: 0,
};
const ONE_HOLDER: SwapSuggestion = { ...GO, technology: 'Rust', poolHolderCount: 1 };

function replyView(
  suggestions: readonly SwapSuggestion[],
  extra: Partial<SwapChatView> = {},
): SwapChatView {
  return swapChatView({
    entries: [
      { id: 1, kind: 'user', text: 'lighter than Java' },
      { id: 2, kind: 'reply', suggestions },
    ],
    remainingTurns: 4,
    ...extra,
  });
}

describe('SwapSuggestionChatComponent', () => {
  async function render(
    chat: SwapChatView,
    pickedSuggestion: SwapSuggestion | null = null,
  ): Promise<ComponentFixture<SwapSuggestionChatComponent>> {
    const fixture = TestBed.createComponent(SwapSuggestionChatComponent);
    fixture.componentRef.setInput('chat', chat);
    fixture.componentRef.setInput('pickedSuggestion', pickedSuggestion);
    await fixture.whenStable();
    return fixture;
  }

  function root(fixture: ComponentFixture<unknown>): HTMLElement {
    return fixture.nativeElement as HTMLElement;
  }

  function text(fixture: ComponentFixture<unknown>): string {
    return root(fixture).textContent;
  }

  function button(fixture: ComponentFixture<unknown>, label: string): HTMLButtonElement {
    const found = Array.from(root(fixture).querySelectorAll('button')).find((candidate) =>
      candidate.textContent.includes(label),
    );
    if (found === undefined) {
      throw new Error(`No button "${label}".`);
    }
    return found;
  }

  function status(fixture: ComponentFixture<unknown>): string {
    return requireElement(root(fixture), '[role="status"]', HTMLElement).textContent.trim();
  }

  async function submit(fixture: ComponentFixture<unknown>): Promise<void> {
    requireElement(root(fixture), 'form', HTMLFormElement).dispatchEvent(
      new Event('submit', { cancelable: true }),
    );
    await fixture.whenStable();
  }

  afterEach(() => {
    document.body.replaceChildren();
  });

  it('explains what is sent and invites a first message when nothing was asked', async () => {
    const fixture = await render(swapChatView());

    expect(requireElement(root(fixture), 'h3', HTMLElement).textContent).toBe(
      'Ask for suggestions',
    );
    expect(text(fixture)).toContain('sent to the AI model');
    expect(text(fixture)).toContain('No suggestions yet.');
  });

  it('shows each suggestion with its skill, reason and people count', async () => {
    const fixture = await render(replyView([GO, ONE_HOLDER]));

    expect(text(fixture)).toContain('You: lighter than Java');
    expect(text(fixture)).toContain('2 suggestions');
    expect(text(fixture)).toContain('Golang');
    expect(text(fixture)).toContain('Small runtime.');
    expect(text(fixture)).toContain('2 people in the pool hold this skill');
    expect(text(fixture)).toContain('1 person in the pool holds this skill');
  });

  it('shows zero holders as text with a warning and still lets the user pick it', async () => {
    const fixture = await render(replyView([KOTLIN]));
    const picked: SwapSuggestion[] = [];
    fixture.componentInstance.picked.subscribe((suggestion) => picked.push(suggestion));

    button(fixture, 'Use this').click();

    expect(text(fixture)).toContain('0 people in the pool hold this skill');
    expect(root(fixture).querySelector('.holders.none')).not.toBeNull();
    expect(picked).toEqual([KOTLIN]);
  });

  it('labels each pick button with its technology', async () => {
    const fixture = await render(replyView([GO]));

    expect(button(fixture, 'Use this').getAttribute('aria-label')).toBe('Use this: Go');
  });

  it('marks the suggestion in use', async () => {
    const fixture = await render(replyView([GO, KOTLIN]), GO);

    expect(text(fixture)).toContain('In use');
    const pressed = Array.from(root(fixture).querySelectorAll('[aria-pressed="true"]'));
    expect(pressed).toHaveLength(1);
  });

  it('marks only the card that was picked when two cards offer the same technology', async () => {
    const earlier: SwapSuggestion = { ...GO };
    const later: SwapSuggestion = { ...GO };
    const fixture = await render(
      swapChatView({
        entries: [
          { id: 1, kind: 'reply', suggestions: [earlier] },
          { id: 2, kind: 'reply', suggestions: [later] },
        ],
      }),
      later,
    );

    const pressed = Array.from(root(fixture).querySelectorAll('[aria-pressed="true"]'));
    const inUse = Array.from(root(fixture).querySelectorAll('.in-use'));

    expect(pressed).toHaveLength(1);
    expect(inUse).toHaveLength(1);
    expect(pressed[0]?.closest('li.entry')).toBe(root(fixture).querySelectorAll('li.entry')[1]);
  });

  it('says so when no usable suggestion is left', async () => {
    const fixture = await render(replyView([]));

    expect(text(fixture)).toContain('No usable suggestions this time.');
    expect(status(fixture)).toBe('No usable suggestions this time.');
  });

  it('announces the number of suggestions ready, then the pick', async () => {
    const fixture = await render(replyView([GO, KOTLIN]));
    expect(status(fixture)).toBe('2 suggestions ready.');

    button(fixture, 'Use this').click();
    await fixture.whenStable();

    expect(status(fixture)).toBe('Go and Golang are filled in. Save swap to use them.');
  });

  it('shows "You asked for alternatives." for an empty message', async () => {
    const fixture = await render(
      swapChatView({ entries: [{ id: 1, kind: 'user', text: '' }], asking: true }),
    );

    expect(text(fixture)).toContain('You asked for alternatives.');
    expect(text(fixture)).toContain('Finding alternatives…');
  });

  it('offers Try again only on the newest retryable error', async () => {
    const fixture = await render(
      swapChatView({
        entries: [
          { id: 1, kind: 'error', message: 'Old.', retryable: true },
          {
            id: 2,
            kind: 'error',
            message: 'The AI model did not answer. Try again.',
            retryable: true,
          },
        ],
      }),
    );
    let retried = 0;
    fixture.componentInstance.retried.subscribe(() => retried++);

    const buttons = Array.from(root(fixture).querySelectorAll('button')).filter((candidate) =>
      candidate.textContent.includes('Try again'),
    );
    buttons[0]?.click();

    expect(buttons).toHaveLength(1);
    expect(retried).toBe(1);
    expect(status(fixture)).toBe('The AI model did not answer. Try again.');
  });

  it('offers no Try again for an error that cannot be retried', async () => {
    const fixture = await render(
      swapChatView({ entries: [{ id: 1, kind: 'error', message: 'Gone.', retryable: false }] }),
    );

    expect(text(fixture)).not.toContain('Try again');
  });

  it('emits the typed message from the composer', async () => {
    const fixture = await render(swapChatView());
    const asked: string[] = [];
    fixture.componentInstance.asked.subscribe((message) => asked.push(message));
    const field = requireElement(root(fixture), 'input', HTMLInputElement);

    field.value = 'something lighter';
    field.dispatchEvent(new Event('input'));
    await submit(fixture);

    expect(asked).toEqual(['something lighter']);
  });

  it('emits an empty message too', async () => {
    const fixture = await render(swapChatView());
    const asked: string[] = [];
    fixture.componentInstance.asked.subscribe((message) => asked.push(message));

    await submit(fixture);

    expect(asked).toEqual(['']);
  });

  it('sends nothing while asking', async () => {
    const fixture = await render(swapChatView({ asking: true }));
    const asked: string[] = [];
    fixture.componentInstance.asked.subscribe((message) => asked.push(message));

    await submit(fixture);

    expect(asked).toEqual([]);
    expect(button(fixture, 'Asking…').getAttribute('aria-disabled')).toBe('true');
  });

  it('shows the turns that are left, with the singular form', async () => {
    const many = await render(replyView([GO]));
    const last = await render(replyView([GO], { remainingTurns: 1 }));

    expect(text(many)).toContain('4 more messages in this conversation.');
    expect(text(last)).toContain('1 more message in this conversation.');
  });

  it('keeps the composer disabled with the limit note when the limit is reached', async () => {
    const fixture = await render(replyView([GO], { remainingTurns: 0, limitReached: true }));

    expect(text(fixture)).toContain('reached its message limit');
    expect(requireElement(root(fixture), 'input', HTMLInputElement).disabled).toBe(true);
    expect(button(fixture, 'Get suggestions').getAttribute('aria-disabled')).toBe('true');
    expect(button(fixture, 'Use this')).toBeTruthy();
  });

  it('moves focus from the composer to the limit note when the limit is reached', async () => {
    const fixture = await render(replyView([GO]));
    document.body.append(root(fixture));
    requireElement(root(fixture), 'input', HTMLInputElement).focus();

    fixture.componentRef.setInput(
      'chat',
      replyView([GO], { remainingTurns: 0, limitReached: true }),
    );
    await fixture.whenStable();

    expect(document.activeElement).toBe(requireElement(root(fixture), '.limit', HTMLElement));
    expect(requireElement(root(fixture), '.limit', HTMLElement).getAttribute('tabindex')).toBe(
      '-1',
    );
  });

  it('moves focus to the message field when Try again is activated', async () => {
    const fixture = await render(
      swapChatView({
        entries: [{ id: 1, kind: 'error', message: 'Off.', retryable: true }],
      }),
    );
    document.body.append(root(fixture));

    button(fixture, 'Try again').click();

    expect(document.activeElement).toBe(requireElement(root(fixture), 'input', HTMLInputElement));
  });

  it('announces a repeated error again', async () => {
    const error = (id: number): SwapChatView =>
      swapChatView({
        entries: [{ id, kind: 'error', message: 'The AI model did not answer.', retryable: true }],
      });
    const fixture = await render(error(1));
    const first = requireElement(root(fixture), '[role="status"] span', HTMLElement);

    fixture.componentRef.setInput('chat', error(2));
    await fixture.whenStable();
    const second = requireElement(root(fixture), '[role="status"] span', HTMLElement);

    expect(second.textContent).toBe('The AI model did not answer.');
    expect(second).not.toBe(first);
    expect(first.isConnected).toBe(false);
  });

  it('shows the API sentence under the field when the message is refused', async () => {
    const fixture = await render(
      swapChatView({ messageError: 'A message can have at most 500 characters.' }),
    );

    expect(text(fixture)).toContain('A message can have at most 500 characters.');
    expect(
      requireElement(root(fixture), 'input', HTMLInputElement).getAttribute('aria-invalid'),
    ).toBe('true');
  });

  it('makes the message field read-only while asking and keeps its text', async () => {
    const fixture = await render(swapChatView());
    const field = requireElement(root(fixture), 'input', HTMLInputElement);
    field.value = 'lighter';
    field.dispatchEvent(new Event('input'));
    await fixture.whenStable();

    fixture.componentRef.setInput('chat', swapChatView({ asking: true }));
    await fixture.whenStable();

    expect(field.readOnly).toBe(true);
    expect(field.disabled).toBe(false);
    expect(field.value).toBe('lighter');
  });

  it('keeps the typed message until an answer arrives, then clears it', async () => {
    const fixture = await render(swapChatView());
    const field = requireElement(root(fixture), 'input', HTMLInputElement);
    field.value = 'lighter';
    field.dispatchEvent(new Event('input'));
    await fixture.whenStable();
    fixture.componentRef.setInput('chat', swapChatView({ messageError: 'Too long.' }));
    await fixture.whenStable();
    expect(requireElement(root(fixture), 'input', HTMLInputElement).value).toBe('lighter');

    fixture.componentRef.setInput('chat', replyView([GO]));
    await fixture.whenStable();

    expect(requireElement(root(fixture), 'input', HTMLInputElement).value).toBe('');
  });
});
