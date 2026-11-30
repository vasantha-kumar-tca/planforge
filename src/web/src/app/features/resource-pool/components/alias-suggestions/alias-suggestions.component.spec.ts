import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { SUGGEST_ALERTS } from '../../data-access/skill-alias-messages';
import { type SkillAliasGroup } from '../../models/skill-alias.model';
import { AliasSuggestionsComponent, type BusyCard } from './alias-suggestions.component';

function suggestion(id: string, canonicalName: string, aliases: string[]): SkillAliasGroup {
  return { id, canonicalName, aliases, status: 'Suggested' };
}

const dotNet = suggestion('g-1', '.NET', ['C#', 'ASP.NET Core']);
const js = suggestion('g-2', 'JavaScript', ['JS']);

describe('AliasSuggestionsComponent', () => {
  let fixture: ComponentFixture<AliasSuggestionsComponent>;
  let emitted: string[];

  function root(): HTMLElement {
    return fixture.nativeElement as HTMLElement;
  }

  function text(element: Element | null | undefined): string {
    return (element?.textContent ?? '').replace(/\s+/g, ' ').trim();
  }

  function cards(): HTMLElement[] {
    return Array.from(root().querySelectorAll<HTMLElement>('li.card'));
  }

  function buttonNamed(name: string): HTMLButtonElement {
    const found = Array.from(root().querySelectorAll('button')).find(
      (candidate) => candidate.getAttribute('aria-label') === name,
    );
    if (found === undefined) {
      throw new Error(`No button named "${name}"`);
    }
    return found;
  }

  async function render(
    groups: SkillAliasGroup[],
    inputs: Record<string, unknown> = {},
  ): Promise<void> {
    fixture = TestBed.createComponent(AliasSuggestionsComponent);
    emitted = [];
    const component = fixture.componentInstance;
    component.confirmRequested.subscribe((id) => emitted.push(`confirm ${id}`));
    component.editRequested.subscribe((id) => emitted.push(`edit ${id}`));
    component.rejectRequested.subscribe((id) => emitted.push(`reject ${id}`));
    component.retryRequested.subscribe(() => emitted.push('retry'));
    component.createRequested.subscribe(() => emitted.push('create'));
    fixture.componentRef.setInput('groups', groups);
    for (const [name, value] of Object.entries(inputs)) {
      fixture.componentRef.setInput(name, value);
    }
    await fixture.whenStable();
  }

  it('renders one card per group in the order given, with its name and aliases', async () => {
    await render([js, dotNet]);

    expect(cards().map((card) => text(card.querySelector('h3')))).toEqual(['JavaScript', '.NET']);
    expect(text(cards()[1]?.querySelector('.aliases'))).toBe('Same skill as: C#, ASP.NET Core');
  });

  it.each([
    [[dotNet], '1 suggestion'],
    [[dotNet, js], '2 suggestions'],
  ])('counts the cards', async (groups, label) => {
    await render(groups);

    expect(text(root().querySelector('.count'))).toBe(label);
  });

  it('labels the list by the "Alias suggestions to review" h2, with card names as h3', async () => {
    await render([dotNet]);

    const heading = root().querySelector('h2');
    const list = root().querySelector('ul');

    expect(heading?.textContent.trim()).toBe('Alias suggestions to review');
    expect(heading?.getAttribute('tabindex')).toBe('-1');
    expect(list?.getAttribute('role')).toBe('list');
    expect(list?.getAttribute('aria-labelledby')).toBe(heading?.id);
  });

  it('says there is nothing to review, and hides the count, when there are no groups', async () => {
    await render([]);

    expect(text(root())).toContain('No suggestions to review.');
    expect(text(root())).toContain(
      'Choose Suggest aliases to ask the assistant which skills mean the same thing.',
    );
    expect(root().querySelector('.count')).toBeNull();
    expect(cards()).toHaveLength(0);
  });

  describe('card buttons', () => {
    it('gives every card Confirm, Edit and Reject, named "{Verb} alias group {name}"', async () => {
      await render([dotNet]);

      expect(buttonNamed('Confirm alias group .NET').textContent.trim()).toBe('Confirm');
      expect(buttonNamed('Edit alias group .NET').textContent.trim()).toBe('Edit');
      expect(buttonNamed('Reject alias group .NET').textContent.trim()).toBe('Reject');
    });

    it('keeps the tab order Confirm, Edit, Reject, card by card', async () => {
      await render([dotNet, js]);

      const order = Array.from(root().querySelectorAll('button')).map((button) =>
        button.getAttribute('aria-label'),
      );

      expect(order).toEqual([
        'Confirm alias group .NET',
        'Edit alias group .NET',
        'Reject alias group .NET',
        'Confirm alias group JavaScript',
        'Edit alias group JavaScript',
        'Reject alias group JavaScript',
      ]);
    });

    it('reports Confirm, Edit and Reject by group id', async () => {
      await render([dotNet, js]);

      buttonNamed('Confirm alias group JavaScript').click();
      buttonNamed('Edit alias group .NET').click();
      buttonNamed('Reject alias group .NET').click();

      expect(emitted).toEqual(['confirm g-2', 'edit g-1', 'reject g-1']);
    });
  });

  describe('a busy card', () => {
    const busyConfirm: BusyCard = { groupId: 'g-1', action: 'confirm' };

    it('shows Confirming… with aria-disabled on the pressed button only', async () => {
      await render([dotNet, js], { busyCard: busyConfirm });

      const busy = cards()[0]?.querySelector('button[data-action="confirm"]');
      const other = cards()[1]?.querySelector('button[data-action="confirm"]');

      expect(text(busy)).toBe('Confirming…');
      expect(busy?.getAttribute('aria-disabled')).toBe('true');
      expect(text(other)).toBe('Confirm');
      expect(other?.hasAttribute('aria-disabled')).toBe(false);
    });

    it('names the busy button after its group, so the name is not lost', async () => {
      await render([dotNet, js], { busyCard: busyConfirm });

      expect(buttonNamed('Confirming alias group .NET').getAttribute('aria-disabled')).toBe('true');
      expect(buttonNamed('Confirm alias group JavaScript')).toBeTruthy();
    });

    it('names a busy Reject after its group', async () => {
      await render([dotNet], { busyCard: { groupId: 'g-1', action: 'reject' } });

      expect(buttonNamed('Rejecting alias group .NET')).toBeTruthy();
    });

    it('shows Rejecting… when Reject is in flight', async () => {
      await render([dotNet], { busyCard: { groupId: 'g-1', action: 'reject' } });

      expect(text(root().querySelector('button[data-action="reject"]'))).toBe('Rejecting…');
    });

    it('ignores every button on every card until the answer, so nothing is emitted', async () => {
      await render([dotNet, js], { busyCard: busyConfirm });

      root()
        .querySelectorAll('button')
        .forEach((button) => {
          button.click();
        });

      expect(emitted).toEqual([]);
    });
  });

  describe('a card error', () => {
    it('shows the message as an alert with a hidden "Error:" prefix under that card only', async () => {
      const message = "'C#' is already in the confirmed group '.NET'.";
      await render([dotNet, js], { cardErrors: { 'g-1': message } });

      const alert = cards()[0]?.querySelector('[role="alert"]');

      expect(alert?.textContent.trim()).toBe(`Error: ${message}`);
      expect(alert?.querySelector('.visually-hidden')?.textContent).toBe('Error: ');
      expect(cards()[1]?.querySelector('[role="alert"]')).toBeNull();
    });

    it('renders no alert element when there is no error', async () => {
      await render([dotNet]);

      expect(root().querySelector('[role="alert"]')).toBeNull();
    });
  });

  describe('the suggest alert', () => {
    it('shows heading, message and a Create alias group button when no AI model is configured', async () => {
      await render([dotNet], { suggestAlert: SUGGEST_ALERTS.notConfigured });

      const alert = root().querySelector('rm-error-state [role="alert"]');

      expect(text(alert)).toContain('Suggestions are not available');
      expect(text(alert)).toContain(
        'Suggestions need an AI model, and none is configured. You can still create groups by hand.',
      );

      alert?.querySelector('button')?.click();

      expect(text(alert?.querySelector('button'))).toBe('Create alias group');
      expect(emitted).toEqual(['create']);
    });

    it.each(['unavailable', 'invalidResponse', 'unreachable'] as const)(
      'shows the %s copy with a Try again button that asks again',
      async (failure) => {
        const copy = SUGGEST_ALERTS[failure];
        await render([], { suggestAlert: copy });

        const alert = root().querySelector('rm-error-state [role="alert"]');
        const button = alert?.querySelector('button');

        expect(text(alert)).toContain(copy.heading);
        expect(text(alert)).toContain(copy.message);
        expect(text(button)).toBe('Try again');

        button?.click();

        expect(emitted).toEqual(['retry']);
      },
    );

    it('leaves the existing cards below the alert', async () => {
      await render([dotNet], { suggestAlert: SUGGEST_ALERTS.unavailable });

      expect(cards()).toHaveLength(1);
    });
  });

  describe('focus', () => {
    it('focuses a card button by group id and reports whether it found one', async () => {
      await render([dotNet, js]);

      expect(fixture.componentInstance.focusCardAction('g-2', 'confirm')).toBe(true);
      expect(document.activeElement).toBe(buttonNamed('Confirm alias group JavaScript'));
      expect(fixture.componentInstance.focusCardAction('missing', 'edit')).toBe(false);
    });

    it('focuses the heading', async () => {
      await render([]);

      fixture.componentInstance.focusHeading();

      expect(document.activeElement).toBe(root().querySelector('h2'));
    });
  });
});
