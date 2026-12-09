import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { requireElement } from '../../../../shared/ui/testing/dom.testing';
import { type BlueprintChatView } from '../../data-access/blueprint-discussion.store';
import { type ProposedBlueprintChange } from '../../models/planning.model';
import { blueprintChatView, proposedChange } from '../../testing/blueprint-chat.testing';
import { BlueprintDiscussionDialogComponent } from './blueprint-discussion-dialog.component';

const AZURE = proposedChange();
const PULSAR = proposedChange({
  layer: 'Messaging',
  currentTechnology: 'RabbitMQ',
  technology: 'Apache Pulsar',
  skillName: 'Pulsar',
  poolHolderCount: 0,
  originIfAccepted: 'Recommended',
  potentialGap: true,
});

function replyView(
  changes: readonly ProposedBlueprintChange[],
  extra: Partial<BlueprintChatView> = {},
  leftOut: readonly string[] = [],
): BlueprintChatView {
  return blueprintChatView({
    entries: [
      { id: 1, kind: 'user', text: 'Why Kubernetes?' },
      {
        id: 2,
        kind: 'reply',
        answer: 'Because of scaling.\nA <b>managed</b> service also scales.',
        changes: changes.map((change) => ({ change, accepted: false })),
        mandatedLayersLeftOut: leftOut,
      },
    ],
    remainingTurns: 6,
    turnsFromServer: true,
    ...extra,
  });
}

describe('BlueprintDiscussionDialogComponent', () => {
  async function render(
    chat: BlueprintChatView,
    inputs: Record<string, unknown> = { open: true },
  ): Promise<ComponentFixture<BlueprintDiscussionDialogComponent>> {
    const fixture = TestBed.createComponent(BlueprintDiscussionDialogComponent);
    fixture.componentRef.setInput('chat', chat);
    for (const [name, value] of Object.entries(inputs)) {
      fixture.componentRef.setInput(name, value);
    }
    document.body.append(fixture.nativeElement as HTMLElement);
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
    const found = Array.from(root(fixture).querySelectorAll('button')).find(
      (candidate) =>
        candidate.textContent.trim() === label || candidate.getAttribute('aria-label') === label,
    );
    if (found === undefined) {
      throw new Error(`No button "${label}".`);
    }
    return found;
  }

  function field(fixture: ComponentFixture<unknown>): HTMLTextAreaElement {
    return requireElement(root(fixture), 'textarea', HTMLTextAreaElement);
  }

  function type(fixture: ComponentFixture<unknown>, value: string): void {
    field(fixture).value = value;
    field(fixture).dispatchEvent(new Event('input'));
  }

  function press(fixture: ComponentFixture<unknown>, init: KeyboardEventInit = {}): KeyboardEvent {
    const event = new KeyboardEvent('keydown', {
      key: 'Enter',
      bubbles: true,
      cancelable: true,
      ...init,
    });
    field(fixture).dispatchEvent(event);
    return event;
  }

  function status(fixture: ComponentFixture<unknown>): string {
    return requireElement(root(fixture), '[role="status"]', HTMLElement).textContent.trim();
  }

  afterEach(() => {
    document.body.replaceChildren();
  });

  it('has a title, an explanation of what is sent, and the first-message invitation', async () => {
    const fixture = await render(blueprintChatView());

    expect(requireElement(root(fixture), 'h2', HTMLElement).textContent).toBe(
      'Discuss the blueprint',
    );
    expect(text(fixture)).toContain('sent to the AI model');
    expect(text(fixture)).toContain('No messages yet.');
    expect(root(fixture).querySelector('dialog')?.getAttribute('aria-describedby')).not.toBeNull();
  });

  it('names the message box "Your message" and the send button "Send"', async () => {
    const fixture = await render(blueprintChatView());

    const label = root(fixture).querySelector(`label[for="${field(fixture).id}"]`);
    expect(label?.textContent.trim()).toBe('Your message');
    expect(button(fixture, 'Send').type).toBe('submit');
  });

  it('shows the user line, the answer as plain text and a card for each change', async () => {
    const fixture = await render(replyView([AZURE, PULSAR]));

    expect(text(fixture)).toContain('You: Why Kubernetes?');
    expect(text(fixture)).toContain('ReqMapper:');
    expect(text(fixture)).toContain('A <b>managed</b> service also scales.');
    expect(root(fixture).querySelector('.answer b')).toBeNull();
    expect(text(fixture)).toContain('2 proposed changes');
    expect(root(fixture).querySelectorAll('rm-blueprint-change-card')).toHaveLength(2);
    expect(text(fixture)).toContain('0 people in the pool hold this skill');
    expect(text(fixture)).toContain('Potential skill gap');
  });

  it('shows the answer without a changes heading when nothing was proposed', async () => {
    const fixture = await render(replyView([]));

    expect(text(fixture)).toContain('ReqMapper:');
    expect(root(fixture).querySelector('rm-blueprint-change-card')).toBeNull();
  });

  it('says "1 proposed change" for one card', async () => {
    const fixture = await render(replyView([AZURE]));

    expect(text(fixture)).toContain('1 proposed change');
    expect(text(fixture)).not.toContain('1 proposed changes');
  });

  it('shows a left-out Mandated layer as a note, not a card', async () => {
    const fixture = await render(replyView([], {}, ['Backend']));

    expect(text(fixture)).toContain('A change to Backend was left out');
    expect(text(fixture)).toContain('Backend is Mandated by your requirements');
    expect(root(fixture).querySelector('rm-blueprint-change-card')).toBeNull();
  });

  it('reports Accept and Undo of a card, and names the new swap count in the status', async () => {
    const view = replyView([AZURE]);
    const fixture = await render(view);
    const accepted: ProposedBlueprintChange[] = [];
    const undone: string[] = [];
    fixture.componentInstance.accepted.subscribe((change) => accepted.push(change));
    fixture.componentInstance.undone.subscribe((layer) => undone.push(layer));

    button(fixture, 'Accept Azure Container Apps for Hosting').click();
    fixture.componentRef.setInput('swapCount', 2);
    await fixture.whenStable();

    expect(accepted).toEqual([AZURE]);
    expect(status(fixture)).toBe('Azure Container Apps for Hosting accepted. 2 swaps pending.');

    button(fixture, 'Accept Azure Container Apps for Hosting').click();
    expect(accepted).toHaveLength(2);
    fixture.componentRef.setInput(
      'chat',
      blueprintChatView({
        entries: [
          { id: 1, kind: 'user', text: 'Why Kubernetes?' },
          {
            id: 2,
            kind: 'reply',
            answer: 'Because.',
            changes: [{ change: AZURE, accepted: true }],
            mandatedLayersLeftOut: [],
          },
        ],
        remainingTurns: 6,
      }),
    );
    await fixture.whenStable();
    button(fixture, 'Undo Azure Container Apps for Hosting').click();
    await fixture.whenStable();

    expect(undone).toEqual(['Hosting']);
    expect(status(fixture)).toBe('Hosting change undone.');
  });

  it('announces an answer without reading it out', async () => {
    const fixture = await render(replyView([AZURE, PULSAR]));

    expect(status(fixture)).toBe('Answer ready, 2 proposed changes.');
  });

  it('sends the message on Send and on Enter, and never on Shift+Enter', async () => {
    const fixture = await render(blueprintChatView());
    const sent: string[] = [];
    fixture.componentInstance.sent.subscribe((message) => sent.push(message));
    type(fixture, 'Why Kubernetes?');
    await fixture.whenStable();

    button(fixture, 'Send').click();
    const shifted = press(fixture, { shiftKey: true });
    const entered = press(fixture);

    expect(shifted.defaultPrevented).toBe(false);
    expect(entered.defaultPrevented).toBe(true);
    expect(sent).toEqual(['Why Kubernetes?', 'Why Kubernetes?']);
  });

  it('clears the box when an answer arrives and keeps it when the message is refused', async () => {
    const fixture = await render(blueprintChatView());
    type(fixture, 'a question');
    await fixture.whenStable();

    fixture.componentRef.setInput('chat', blueprintChatView({ messageError: 'Too long.' }));
    await fixture.whenStable();
    expect(field(fixture).value).toBe('a question');
    expect(text(fixture)).toContain('Too long.');
    expect(field(fixture).getAttribute('aria-invalid')).toBe('true');

    fixture.componentRef.setInput('chat', replyView([]));
    await fixture.whenStable();
    expect(field(fixture).value).toBe('');
  });

  it('is busy while asking: Sending…, a thinking row, a read-only box, no second send', async () => {
    const fixture = await render(blueprintChatView({ asking: true }));
    const sent = vi.fn();
    fixture.componentInstance.sent.subscribe(sent);

    expect(text(fixture)).toContain('Sending…');
    expect(text(fixture)).toContain('ReqMapper is thinking…');
    expect(field(fixture).readOnly).toBe(true);
    requireElement(root(fixture), 'form', HTMLFormElement).dispatchEvent(
      new Event('submit', { cancelable: true }),
    );
    press(fixture);

    expect(sent).not.toHaveBeenCalled();
  });

  it('counts the messages left, in singular and plural', async () => {
    const fixture = await render(replyView([], { remainingTurns: 7 }));
    expect(text(fixture)).toContain('7 more messages in this conversation.');

    fixture.componentRef.setInput('chat', replyView([], { remainingTurns: 1 }));
    await fixture.whenStable();
    expect(text(fixture)).toContain('1 more message in this conversation.');
  });

  it('says how many messages the conversation allows before the first answer', async () => {
    const fixture = await render(
      blueprintChatView({ remainingTurns: 3, maxMessageCharacters: 300 }),
    );

    expect(text(fixture)).toContain('Up to 3 messages in this conversation.');
    expect(text(fixture)).not.toContain('more message');

    fixture.componentRef.setInput('chat', blueprintChatView({ remainingTurns: 1 }));
    await fixture.whenStable();
    expect(text(fixture)).toContain('Up to 1 message in this conversation.');
  });

  it('disables the composer at the limit, says so, and focuses the note', async () => {
    const fixture = await render(replyView([], { remainingTurns: 0, limitReached: true }));
    const sent = vi.fn();
    fixture.componentInstance.sent.subscribe(sent);

    expect(text(fixture)).toContain('This conversation has reached its message limit.');
    expect(field(fixture).disabled).toBe(true);
    expect(button(fixture, 'Send').getAttribute('aria-disabled')).toBe('true');
    expect(text(fixture)).not.toContain('more message');
    expect(document.activeElement).toBe(root(fixture).querySelector('.limit'));
    button(fixture, 'Send').click();
    expect(sent).not.toHaveBeenCalled();
  });

  it('puts focus in the message box on open', async () => {
    const fixture = await render(blueprintChatView());

    expect(document.activeElement).toBe(field(fixture));
  });

  it('keeps focus on the card button when Accept turns it into Undo, and back', async () => {
    const withAccepted = (accepted: boolean): BlueprintChatView =>
      blueprintChatView({
        entries: [
          { id: 1, kind: 'user', text: 'Why Kubernetes?' },
          {
            id: 2,
            kind: 'reply',
            answer: 'Because.',
            changes: [{ change: AZURE, accepted }],
            mandatedLayersLeftOut: [],
          },
        ],
        remainingTurns: 6,
      });
    const fixture = await render(withAccepted(false));
    const cardButton = button(fixture, 'Accept Azure Container Apps for Hosting');

    cardButton.focus();
    cardButton.click();
    fixture.componentRef.setInput('chat', withAccepted(true));
    await fixture.whenStable();

    expect(button(fixture, 'Undo Azure Container Apps for Hosting')).toBe(cardButton);
    expect(document.activeElement).toBe(cardButton);

    cardButton.click();
    fixture.componentRef.setInput('chat', withAccepted(false));
    await fixture.whenStable();

    expect(document.activeElement).toBe(cardButton);
  });

  it('limits the box to the length the chat allows and says so in the hint', async () => {
    const fixture = await render(blueprintChatView({ maxMessageCharacters: 40 }));

    expect(field(fixture).maxLength).toBe(40);
    expect(text(fixture)).toContain('Up to 40 characters.');

    fixture.componentRef.setInput('chat', blueprintChatView({ maxMessageCharacters: 300 }));
    await fixture.whenStable();

    expect(field(fixture).maxLength).toBe(300);
    expect(text(fixture)).toContain('Up to 300 characters.');
  });

  it('offers Try again only on the newest error, and moves focus to the box first', async () => {
    const fixture = await render(
      blueprintChatView({
        entries: [
          {
            id: 1,
            kind: 'error',
            message: 'The AI model did not answer. Try again.',
            action: 'retry',
          },
          { id: 2, kind: 'user', text: 'again' },
          {
            id: 3,
            kind: 'error',
            message: 'Could not reach the server. Try again.',
            action: 'retry',
          },
        ],
      }),
    );
    const retried = vi.fn();
    fixture.componentInstance.retried.subscribe(retried);

    expect(
      Array.from(root(fixture).querySelectorAll('button')).filter(
        (candidate) => candidate.textContent.trim() === 'Try again',
      ),
    ).toHaveLength(1);
    button(fixture, 'Try again').click();

    expect(retried).toHaveBeenCalledOnce();
    expect(document.activeElement).toBe(field(fixture));
    expect(status(fixture)).toBe('Could not reach the server. Try again.');
  });

  it('shows no retry button for an error that cannot be retried', async () => {
    const fixture = await render(
      blueprintChatView({
        entries: [
          {
            id: 1,
            kind: 'error',
            message: 'The AI model is not set up, so the discussion is not available.',
            action: 'none',
          },
        ],
      }),
    );

    expect(text(fixture)).toContain('not set up');
    expect(text(fixture)).not.toContain('Try again');
  });

  it('offers a fresh start inside a "could not be sent" error', async () => {
    const fixture = await render(
      blueprintChatView({
        entries: [
          {
            id: 1,
            kind: 'error',
            message: 'The conversation could not be sent.',
            action: 'startOver',
          },
        ],
      }),
    );
    const startedOver = vi.fn();
    fixture.componentInstance.startedOver.subscribe(startedOver);

    const buttons = Array.from(root(fixture).querySelectorAll('button')).filter(
      (candidate) => candidate.textContent.trim() === 'Start a new conversation',
    );
    expect(buttons).toHaveLength(2);
    buttons[0]?.click();

    expect(startedOver).toHaveBeenCalledOnce();
  });

  it('starts a new conversation and closes from the footer, and on Escape', async () => {
    const fixture = await render(blueprintChatView());
    const startedOver = vi.fn();
    const closed = vi.fn();
    fixture.componentInstance.startedOver.subscribe(startedOver);
    fixture.componentInstance.closed.subscribe(closed);

    button(fixture, 'Start a new conversation').click();
    button(fixture, 'Close').click();
    requireElement(root(fixture), 'dialog', HTMLDialogElement).dispatchEvent(
      new Event('cancel', { cancelable: true }),
    );
    button(fixture, 'Close discussion').click();

    expect(startedOver).toHaveBeenCalledOnce();
    expect(closed).toHaveBeenCalledTimes(3);
  });

  it('keeps the dialog closed until it is opened', async () => {
    const fixture = await render(blueprintChatView(), { open: false });

    expect(requireElement(root(fixture), 'dialog', HTMLDialogElement).open).toBe(false);

    fixture.componentRef.setInput('open', true);
    await fixture.whenStable();

    expect(requireElement(root(fixture), 'dialog', HTMLDialogElement).open).toBe(true);
  });
});
