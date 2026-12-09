import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { requireElement } from '../../../../shared/ui/testing/dom.testing';
import { type SwapChatView } from '../../data-access/swap-suggestions.store';
import { type ChoiceSwap } from '../../models/planning.model';
import { techChoice } from '../../testing/planning.testing';
import { swapChatView } from '../../testing/swap-chat.testing';
import { SwapChoiceDialogComponent, type SwapDraft } from './swap-choice-dialog.component';

describe('SwapChoiceDialogComponent', () => {
  async function render(
    pending: ChoiceSwap | null = null,
    chat: SwapChatView = swapChatView(),
  ): Promise<ComponentFixture<SwapChoiceDialogComponent>> {
    const fixture = TestBed.createComponent(SwapChoiceDialogComponent);
    fixture.componentRef.setInput('choice', techChoice());
    fixture.componentRef.setInput('pending', pending);
    fixture.componentRef.setInput('chat', chat);
    await fixture.whenStable();
    return fixture;
  }

  function root(fixture: ComponentFixture<unknown>): HTMLElement {
    return fixture.nativeElement as HTMLElement;
  }

  function inputs(fixture: ComponentFixture<unknown>): HTMLInputElement[] {
    return Array.from(root(fixture).querySelectorAll('input'));
  }

  function type(field: HTMLInputElement | undefined, value: string): void {
    if (field === undefined) {
      throw new Error('The field is missing.');
    }
    field.value = value;
    field.dispatchEvent(new Event('input'));
  }

  async function save(fixture: ComponentFixture<unknown>): Promise<void> {
    requireElement(root(fixture), 'button[form="swap-choice-form"]', HTMLButtonElement).click();
    await fixture.whenStable();
  }

  afterEach(() => {
    document.body.replaceChildren();
  });

  it('names the layer and the current choice and puts focus on Technology', async () => {
    const fixture = await render();

    expect(requireElement(root(fixture), 'h2', HTMLElement).textContent).toBe(
      'Swap Hosting technology',
    );
    expect(root(fixture).textContent).toContain('Current choice: Azure App Service (Mandated).');
    expect(document.activeElement).toBe(inputs(fixture)[0]);
  });

  it('hands back the trimmed technology and skill for the layer', async () => {
    const fixture = await render();
    const drafts: SwapDraft[] = [];
    fixture.componentInstance.saved.subscribe((draft) => drafts.push(draft));

    type(inputs(fixture)[0], '  AWS ');
    type(inputs(fixture)[1], 'Amazon Web Services');
    await save(fixture);

    expect(drafts).toEqual([
      { layer: 'Hosting', technology: 'AWS', skillName: 'Amazon Web Services' },
    ]);
  });

  it('asks for both fields and saves nothing while one is empty', async () => {
    const fixture = await render();
    const drafts: SwapDraft[] = [];
    fixture.componentInstance.saved.subscribe((draft) => drafts.push(draft));

    type(inputs(fixture)[0], 'AWS');
    await save(fixture);

    expect(root(fixture).textContent).toContain('Enter a skill name.');
    expect(root(fixture).textContent).not.toContain('Enter a technology.');
    expect(drafts).toEqual([]);
  });

  it('starts from the pending swap when editing it', async () => {
    const fixture = await render({
      layer: 'Hosting',
      technology: 'AWS',
      skillName: 'AWS Cloud',
      mandatedSwapConfirmed: true,
    });

    expect(inputs(fixture).map((field) => field.value)).toEqual(['AWS', 'AWS Cloud', '']);
  });

  it('is cancelled by the Cancel button', async () => {
    const fixture = await render();
    let cancelled = 0;
    fixture.componentInstance.cancelled.subscribe(() => cancelled++);

    const cancel = Array.from(root(fixture).querySelectorAll('button')).find((button) =>
      button.textContent.includes('Cancel'),
    );
    cancel?.click();

    expect(cancelled).toBe(1);
  });

  describe('suggestions', () => {
    const reply: SwapChatView = swapChatView({
      entries: [
        { id: 1, kind: 'user', text: 'lighter' },
        {
          id: 2,
          kind: 'reply',
          suggestions: [
            { technology: 'Go', skillName: 'Golang', reason: 'Small.', poolHolderCount: 2 },
          ],
        },
      ],
    });

    function button(fixture: ComponentFixture<unknown>, label: string): HTMLButtonElement {
      const found = Array.from(root(fixture).querySelectorAll('button')).find((candidate) =>
        candidate.textContent.includes(label),
      );
      if (found === undefined) {
        throw new Error(`No button "${label}".`);
      }
      return found;
    }

    it('fills both fields from a suggestion and saves nothing', async () => {
      const fixture = await render(null, reply);
      const drafts: SwapDraft[] = [];
      fixture.componentInstance.saved.subscribe((draft) => drafts.push(draft));

      button(fixture, 'Use this').click();
      await fixture.whenStable();

      expect(
        inputs(fixture)
          .slice(0, 2)
          .map((field) => field.value),
      ).toEqual(['Go', 'Golang']);
      expect(drafts).toEqual([]);
      expect(button(fixture, 'Use this').getAttribute('aria-pressed')).toBe('true');
    });

    it('stops marking the suggestion as in use once a field changes', async () => {
      const fixture = await render(null, reply);
      button(fixture, 'Use this').click();
      await fixture.whenStable();

      type(inputs(fixture)[0], 'Go lang');
      await fixture.whenStable();

      expect(button(fixture, 'Use this').getAttribute('aria-pressed')).toBeNull();
    });

    it('sends a message from the chat box without saving the swap', async () => {
      const fixture = await render(null, reply);
      const drafts: SwapDraft[] = [];
      const asked: string[] = [];
      fixture.componentInstance.saved.subscribe((draft) => drafts.push(draft));
      fixture.componentInstance.suggestionsAsked.subscribe((message) => asked.push(message));
      type(inputs(fixture)[0], 'AWS');
      type(inputs(fixture)[1], 'AWS');

      type(inputs(fixture)[2], 'on the JVM');
      const form = requireElement(root(fixture), 'section form', HTMLFormElement);
      form.dispatchEvent(new Event('submit', { cancelable: true }));
      await fixture.whenStable();

      expect(asked).toEqual(['on the JVM']);
      expect(drafts).toEqual([]);
    });

    it('keeps the chat box outside the swap form', async () => {
      const fixture = await render(null, reply);

      const swapForm = requireElement(root(fixture), '#swap-choice-form', HTMLFormElement);

      expect(swapForm.querySelector('form')).toBeNull();
      expect(swapForm.contains(inputs(fixture)[2] ?? null)).toBe(false);
    });

    it('reports Try again', async () => {
      const failed = swapChatView({
        entries: [
          {
            id: 1,
            kind: 'error',
            message: 'The AI model did not answer. Try again.',
            retryable: true,
          },
        ],
      });
      const fixture = await render(null, failed);
      let retried = 0;
      fixture.componentInstance.suggestionsRetried.subscribe(() => retried++);

      button(fixture, 'Try again').click();

      expect(retried).toBe(1);
    });
  });
});
