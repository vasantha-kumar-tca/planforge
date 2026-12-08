import { ApplicationRef } from '@angular/core';
import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { requireElement } from '../testing/dom.testing';
import {
  chooseOption,
  comboboxOf,
  isOptionListOpen,
  openOptionList,
  optionLabels,
  pressKey,
} from '../testing/option-list.testing';
import { ComboboxField } from './combobox-field';

const skills = ['React', 'React Native', 'Angular', 'Preact'];

describe('ComboboxField', () => {
  let fixture: ComponentFixture<ComboboxField>;

  function root(): HTMLElement {
    return fixture.nativeElement as HTMLElement;
  }

  function input(): HTMLInputElement {
    return requireElement(root(), 'input', HTMLInputElement);
  }

  function activeLabel(): string | undefined {
    const id = input().getAttribute('aria-activedescendant');
    return id === null ? undefined : root().querySelector(`[id="${id}"]`)?.textContent.trim();
  }

  async function type(text: string): Promise<void> {
    input().focus();
    input().value = text;
    input().dispatchEvent(new InputEvent('input', { bubbles: true, inputType: 'insertText' }));
    await fixture.whenStable();
  }

  async function render(inputs: Record<string, unknown> = {}): Promise<void> {
    fixture = TestBed.createComponent(ComboboxField);
    fixture.componentRef.setInput('fieldId', 'main-skill');
    fixture.componentRef.setInput('label', 'Main skill name');
    fixture.componentRef.setInput('suggestions', skills);
    for (const [name, value] of Object.entries(inputs)) {
      fixture.componentRef.setInput(name, value);
    }
    await fixture.whenStable();
  }

  it('is a labelled combobox with list autocomplete and no browser suggestions', async () => {
    await render();
    expect(root().querySelector('label')?.htmlFor).toBe('main-skill');
    expect(input().id).toBe('main-skill');
    expect(input().getAttribute('role')).toBe('combobox');
    expect(input().getAttribute('autocomplete')).toBe('off');
    expect(input().hasAttribute('list')).toBe(false);
  });

  it('declares list autocomplete while its list is open', async () => {
    await render();
    await type('rea');
    expect(input().getAttribute('aria-autocomplete')).toBe('list');
  });

  it('shows the value and emits on every keystroke', async () => {
    await render({ value: 'Rea' });
    expect(input().value).toBe('Rea');
    const changes: string[] = [];
    fixture.componentInstance.value.subscribe((value) => changes.push(value));

    await type('Reac');
    await type('React');

    expect(changes).toEqual(['Reac', 'React']);
  });

  it('opens on typing with matches, prefix matches first', async () => {
    await render({ suggestions: ['Preact', 'React Native', 'React'] });
    await type('rea');
    expect(input().getAttribute('aria-expanded')).toBe('true');
    expect(optionLabels(root())).toEqual(['React Native', 'React', 'Preact']);
  });

  it('shows one muted line and says so when nothing matches, and keeps the text', async () => {
    await render({ noMatchText: 'No pool skill matches. Your name is kept.' });
    await type('Cobol');
    expect(optionLabels(root())).toEqual([]);
    expect(root().querySelector('.empty')?.textContent).toBe(
      'No pool skill matches. Your name is kept.',
    );
    expect(root().querySelector('[role="status"]')?.textContent).toBe(
      'No pool skill matches. Your name is kept.',
    );
    expect(fixture.componentInstance.value()).toBe('Cobol');
  });

  it('announces the number of suggestions', async () => {
    await render();
    await type('rea');
    expect(root().querySelector('[role="status"]')?.textContent).toBe('3 suggestions');
    await type('Angular');
    expect(root().querySelector('[role="status"]')?.textContent).toBe('1 suggestion');
  });

  it('never opens and shows no chevron without suggestions', async () => {
    await render({ suggestions: [] });
    await type('abc');
    input().dispatchEvent(new KeyboardEvent('keydown', { key: 'ArrowDown', bubbles: true }));
    await TestBed.inject(ApplicationRef).whenStable();
    expect(isOptionListOpen(root())).toBe(false);
    expect(input().hasAttribute('aria-expanded')).toBe(false);
    expect(input().hasAttribute('role')).toBe(false);
    expect(root().querySelector('button')).toBeNull();
  });

  describe('keyboard', () => {
    it('ArrowDown opens the list on the first option and moves one at a time without wrapping', async () => {
      await render({ value: 'Re' });
      input().focus();
      await pressKey(root(), 'ArrowDown');
      expect(isOptionListOpen(root())).toBe(true);
      expect(activeLabel()).toBe('React');
      await pressKey(root(), 'ArrowDown');
      expect(activeLabel()).toBe('React Native');
      await pressKey(root(), 'ArrowDown');
      expect(activeLabel()).toBe('Preact');
      await pressKey(root(), 'ArrowDown');
      expect(activeLabel()).toBe('Preact');
      await pressKey(root(), 'ArrowUp');
      expect(activeLabel()).toBe('React Native');
    });

    it('does not change the text while moving through the list', async () => {
      await render({ value: 'Re' });
      await pressKey(root(), 'ArrowDown');
      await pressKey(root(), 'ArrowDown');
      expect(input().value).toBe('Re');
      expect(fixture.componentInstance.value()).toBe('Re');
    });

    it('ArrowUp opens the list on the last option', async () => {
      await render({ value: 'Re' });
      await pressKey(root(), 'ArrowUp');
      expect(activeLabel()).toBe('Preact');
    });

    it('Alt+ArrowDown opens the list without moving, Alt+ArrowUp closes it', async () => {
      await render({ value: 'Re' });
      await pressKey(root(), 'ArrowDown', { altKey: true });
      expect(isOptionListOpen(root())).toBe(true);
      expect(root().querySelector('.navigated')).toBeNull();
      await pressKey(root(), 'ArrowUp', { altKey: true });
      expect(isOptionListOpen(root())).toBe(false);
    });

    it('Enter fills the active option, closes the list and does not submit', async () => {
      await render({ value: 'rea' });
      await pressKey(root(), 'ArrowDown');
      await pressKey(root(), 'ArrowDown');

      const event = await pressKey(root(), 'Enter');

      expect(event.defaultPrevented).toBe(true);
      expect(fixture.componentInstance.value()).toBe('React Native');
      expect(input().value).toBe('React Native');
      expect(isOptionListOpen(root())).toBe(false);
    });

    it('Enter without an active option closes the list and leaves the event alone to submit the form', async () => {
      await render();
      await type('rea');
      const reachedParent = vi.fn();
      root().parentElement?.addEventListener('keydown', reachedParent);

      const event = await pressKey(root(), 'Enter');

      expect(event.defaultPrevented).toBe(false);
      expect(isOptionListOpen(root())).toBe(false);
      expect(fixture.componentInstance.value()).toBe('rea');
    });

    it('Enter with the list closed is left alone', async () => {
      await render({ value: 'x' });
      const event = await pressKey(root(), 'Enter');
      expect(event.defaultPrevented).toBe(false);
    });

    it.each(['ArrowDown', 'ArrowUp'])(
      'Enter after %s with no matches still submits and keeps the text',
      async (key) => {
        await render();
        await type('Cobol');

        await pressKey(root(), key);
        const event = await pressKey(root(), 'Enter');

        expect(event.defaultPrevented).toBe(false);
        expect(isOptionListOpen(root())).toBe(false);
        expect(fixture.componentInstance.value()).toBe('Cobol');
      },
    );

    it('Escape closes the open list, keeps the text and stops at the field', async () => {
      await render();
      const reachedParent = vi.fn();
      root().parentElement?.addEventListener('keydown', reachedParent);
      await type('rea');

      const event = await pressKey(root(), 'Escape');

      expect(event.defaultPrevented).toBe(true);
      expect(isOptionListOpen(root())).toBe(false);
      expect(fixture.componentInstance.value()).toBe('rea');
      expect(reachedParent).not.toHaveBeenCalled();
    });

    it('a second Escape, with the list closed, reaches the dialog', async () => {
      await render();
      await type('rea');
      await pressKey(root(), 'Escape');
      const event = await pressKey(root(), 'Escape');
      expect(event.defaultPrevented).toBe(false);
    });

    it('leaves Home and End to the text caret', async () => {
      await render({ value: 'Re' });
      await pressKey(root(), 'ArrowDown');
      const home = await pressKey(root(), 'Home');
      expect(home.defaultPrevented).toBe(false);
      expect(activeLabel()).toBe('React');
      await pressKey(root(), 'ArrowDown');
      await pressKey(root(), 'End');
      expect(activeLabel()).toBe('React Native');
    });

    it('Tab closes the list and keeps the typed text', async () => {
      await render();
      await type('rea');
      await pressKey(root(), 'ArrowDown');
      await pressKey(root(), 'Tab');
      expect(isOptionListOpen(root())).toBe(false);
      expect(fixture.componentInstance.value()).toBe('rea');
    });
  });

  describe('pointer', () => {
    it('clicking an option fills it, closes the list and keeps focus in the input', async () => {
      await render();
      await type('rea');

      await chooseOption(root(), 'React Native');

      expect(fixture.componentInstance.value()).toBe('React Native');
      expect(input().value).toBe('React Native');
      expect(isOptionListOpen(root())).toBe(false);
      expect(document.activeElement).toBe(input());
    });

    it('the chevron opens the full list filtered by the current text', async () => {
      await render({ value: 'Angular' });
      const chevron = requireElement(root(), 'button', HTMLButtonElement);
      expect(chevron.getAttribute('aria-label')).toBe('Show suggestions');
      expect(chevron.tabIndex).toBe(-1);

      chevron.click();
      await fixture.whenStable();

      expect(optionLabels(root())).toEqual(['Angular']);
      expect(document.activeElement).toBe(input());
    });

    it('the chevron on empty text lists every suggestion', async () => {
      await render();
      requireElement(root(), 'button', HTMLButtonElement).click();
      await fixture.whenStable();
      expect(optionLabels(root())).toEqual(skills);
    });
  });

  it('marks the suggestion equal to the text as selected', async () => {
    await render({ value: 'Angular' });
    await openOptionList(root());
    expect(root().querySelector('[aria-selected="true"]')?.textContent.trim()).toBe('Angular');
  });

  it('shows errors with a hidden "Error:" prefix and marks the input invalid', async () => {
    await render({ errors: ['Enter a name.'] });
    expect(root().querySelector('.error')?.textContent).toBe('Error: Enter a name.');
    expect(comboboxOf(root()).getAttribute('aria-invalid')).toBe('true');
    expect(input().getAttribute('aria-describedby')).toBe('main-skill-error');
  });

  it('describes the input by its hint and turns spell checking off on request', async () => {
    await render({ hint: 'Pick or type.', spellcheck: false });
    expect(input().getAttribute('aria-describedby')).toBe('main-skill-hint');
    expect(input().getAttribute('spellcheck')).toBe('false');
    expect(input().hasAttribute('aria-invalid')).toBe(false);
  });

  it('moves focus to the input when focus() is called', async () => {
    await render();
    fixture.componentInstance.focus();
    expect(document.activeElement).toBe(input());
  });
});
