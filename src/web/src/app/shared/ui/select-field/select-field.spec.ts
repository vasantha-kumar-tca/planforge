import { type ComponentFixture, TestBed } from '@angular/core/testing';
import {
  chooseOption,
  comboboxOf,
  isOptionListOpen,
  openOptionList,
  optionLabels,
  pressKey,
} from '../testing/option-list.testing';
import { SelectField, type SelectOption } from './select-field';

const proficiencies: SelectOption[] = [1, 2, 3, 4, 5].map((level) => ({
  value: String(level),
  label: `Level ${String(level)}`,
}));

describe('SelectField', () => {
  let fixture: ComponentFixture<SelectField>;

  function root(): HTMLElement {
    return fixture.nativeElement as HTMLElement;
  }

  function activeLabel(): string | undefined {
    const id = comboboxOf(root()).getAttribute('aria-activedescendant');
    return id === null ? undefined : root().querySelector(`[id="${id}"]`)?.textContent.trim();
  }

  async function render(inputs: Record<string, unknown> = {}): Promise<void> {
    fixture = TestBed.createComponent(SelectField);
    fixture.componentRef.setInput('fieldId', 'skill-1-proficiency');
    fixture.componentRef.setInput('label', 'Proficiency');
    fixture.componentRef.setInput('options', proficiencies);
    for (const [name, value] of Object.entries(inputs)) {
      fixture.componentRef.setInput(name, value);
    }
    await fixture.whenStable();
  }

  it('is a combobox named by its label, with the label pointing at it', async () => {
    await render();
    const combobox = comboboxOf(root());
    expect(combobox.id).toBe('skill-1-proficiency');
    expect(combobox.getAttribute('aria-labelledby')).toBe('skill-1-proficiency-label');
    expect(root().querySelector('label')?.id).toBe('skill-1-proficiency-label');
    expect(root().querySelector('select')).toBeNull();
  });

  it('shows the placeholder, muted, until an option is chosen', async () => {
    await render({ placeholder: 'Select' });
    expect(comboboxOf(root()).textContent.trim()).toBe('Select');
    expect(root().querySelector('.placeholder')).not.toBeNull();
  });

  it('shows the label of the selected option', async () => {
    await render({ placeholder: 'Select', value: '4' });
    expect(comboboxOf(root()).textContent.trim()).toBe('Level 4');
    expect(root().querySelector('.placeholder')).toBeNull();
  });

  it('opens a list with the placeholder first, then every option', async () => {
    await render({ placeholder: 'Select' });
    await openOptionList(root());
    const combobox = comboboxOf(root());
    expect(combobox.getAttribute('aria-expanded')).toBe('true');
    expect(root().querySelector('[role="listbox"]')?.id).toBe(
      combobox.getAttribute('aria-controls'),
    );
    expect(root().querySelector('[role="listbox"]')?.getAttribute('aria-labelledby')).toBe(
      'skill-1-proficiency-label',
    );
    expect(optionLabels(root())).toEqual([
      'Select',
      ...proficiencies.map((option) => option.label),
    ]);
  });

  it('marks the selected option with aria-selected and a check icon, and starts on it', async () => {
    await render({ value: '3' });
    await openOptionList(root());
    const options = Array.from(root().querySelectorAll('[role="option"]'));
    expect(options.map((option) => option.getAttribute('aria-selected'))).toEqual([
      'false',
      'false',
      'true',
      'false',
      'false',
    ]);
    expect(options.map((option) => option.querySelector('rm-icon') !== null)).toEqual([
      false,
      false,
      true,
      false,
      false,
    ]);
    expect(activeLabel()).toBe('Level 3');
  });

  it('chooses the clicked option once, closes the list and keeps focus on the control', async () => {
    await render();
    const changes: string[] = [];
    fixture.componentInstance.value.subscribe((value) => changes.push(value));
    await openOptionList(root());

    await chooseOption(root(), 'Level 2');

    expect(fixture.componentInstance.value()).toBe('2');
    expect(changes).toEqual(['2']);
    expect(isOptionListOpen(root())).toBe(false);
    expect(comboboxOf(root()).getAttribute('aria-expanded')).toBe('false');
    expect(comboboxOf(root()).textContent.trim()).toBe('Level 2');
    expect(document.activeElement).toBe(comboboxOf(root()));
  });

  it('closes without emitting when the chosen option is already selected', async () => {
    await render({ value: '2' });
    const changes: string[] = [];
    fixture.componentInstance.value.subscribe((value) => changes.push(value));
    await openOptionList(root());

    await chooseOption(root(), 'Level 2');

    expect(changes).toEqual([]);
    expect(fixture.componentInstance.value()).toBe('2');
    expect(isOptionListOpen(root())).toBe(false);
  });

  it('keeps the selection when it is chosen again after a no-change commit', async () => {
    await render({ value: '2' });
    await openOptionList(root());
    await chooseOption(root(), 'Level 2');
    await openOptionList(root());

    expect(root().querySelector('[aria-selected="true"]')?.textContent.trim()).toBe('Level 2');
  });

  describe('keyboard, list closed', () => {
    it.each([['ArrowDown'], ['Enter'], [' ']])(
      '%j opens the list on the selected option',
      async (key) => {
        await render({ value: '3' });
        comboboxOf(root()).focus();
        await pressKey(root(), key);
        expect(isOptionListOpen(root())).toBe(true);
        expect(activeLabel()).toBe('Level 3');
      },
    );

    it('ArrowUp and Alt+ArrowDown open the list', async () => {
      await render({ value: '3' });
      await pressKey(root(), 'ArrowUp');
      expect(isOptionListOpen(root())).toBe(true);
      await pressKey(root(), 'Escape');
      await pressKey(root(), 'ArrowDown', { altKey: true });
      expect(isOptionListOpen(root())).toBe(true);
    });

    it('opens on the first option with Home and on the last with End', async () => {
      await render({ value: '3' });
      await pressKey(root(), 'Home');
      expect(activeLabel()).toBe('Level 1');
      await pressKey(root(), 'Escape');
      await pressKey(root(), 'End');
      expect(activeLabel()).toBe('Level 5');
    });

    it('opens on the first option that starts with the typed character', async () => {
      await render({
        options: [
          { value: 'p', label: 'Priya Shah' },
          { value: 'r', label: 'Rahul Mehta' },
          { value: 'ra', label: 'Rani Das' },
        ],
      });
      await pressKey(root(), 'r');
      expect(isOptionListOpen(root())).toBe(true);
      expect(activeLabel()).toBe('Rahul Mehta');
    });

    it('does not prevent keys that are not list keys, so Tab moves on', async () => {
      await render();
      const event = await pressKey(root(), 'Tab');
      expect(event.defaultPrevented).toBe(false);
      expect(isOptionListOpen(root())).toBe(false);
    });
  });

  describe('keyboard, list open', () => {
    it('moves one option with ArrowDown and ArrowUp, without wrapping', async () => {
      await render({ value: '1' });
      await openOptionList(root());
      await pressKey(root(), 'ArrowUp');
      expect(activeLabel()).toBe('Level 1');
      await pressKey(root(), 'ArrowDown');
      expect(activeLabel()).toBe('Level 2');
      await pressKey(root(), 'ArrowUp');
      expect(activeLabel()).toBe('Level 1');
    });

    it('jumps with Home and End', async () => {
      await render({ value: '3' });
      await openOptionList(root());
      await pressKey(root(), 'End');
      expect(activeLabel()).toBe('Level 5');
      await pressKey(root(), 'Home');
      expect(activeLabel()).toBe('Level 1');
    });

    it('chooses the active option with Enter and closes', async () => {
      await render({ value: '1' });
      await openOptionList(root());
      await pressKey(root(), 'ArrowDown');
      await pressKey(root(), 'Enter');
      expect(fixture.componentInstance.value()).toBe('2');
      expect(isOptionListOpen(root())).toBe(false);
    });

    it('chooses the active option with Space and closes', async () => {
      await render({ value: '1' });
      await openOptionList(root());
      await pressKey(root(), 'ArrowDown');
      await pressKey(root(), ' ');
      expect(fixture.componentInstance.value()).toBe('2');
      expect(isOptionListOpen(root())).toBe(false);
    });

    it('chooses the active option with Alt+ArrowUp and closes', async () => {
      await render({ value: '1' });
      await openOptionList(root());
      await pressKey(root(), 'ArrowDown');
      await pressKey(root(), 'ArrowUp', { altKey: true });
      expect(fixture.componentInstance.value()).toBe('2');
      expect(isOptionListOpen(root())).toBe(false);
    });

    it('jumps to an option by typing its first letters (type-ahead)', async () => {
      await render({
        value: 'p',
        options: [
          { value: 'p', label: 'Priya Shah' },
          { value: 'r', label: 'Rahul Mehta' },
          { value: 'ra', label: 'Rani Das' },
        ],
      });
      await openOptionList(root());
      await pressKey(root(), 'r');
      await pressKey(root(), 'a');
      await pressKey(root(), 'n');
      expect(activeLabel()).toBe('Rani Das');
    });

    it('closes on Escape without changing the value and stops the event at the field', async () => {
      await render({ value: '2' });
      const reachedParent = vi.fn();
      root().parentElement?.addEventListener('keydown', reachedParent);
      await openOptionList(root());
      await pressKey(root(), 'ArrowDown');

      const event = await pressKey(root(), 'Escape');

      expect(event.defaultPrevented).toBe(true);
      expect(isOptionListOpen(root())).toBe(false);
      expect(fixture.componentInstance.value()).toBe('2');
      expect(reachedParent).not.toHaveBeenCalled();
    });

    it('lets Escape through when the list is closed, so a dialog can close', async () => {
      await render();
      const event = await pressKey(root(), 'Escape');
      expect(event.defaultPrevented).toBe(false);
    });

    it('closes on Tab without changing the value', async () => {
      await render({ value: '2' });
      await openOptionList(root());
      await pressKey(root(), 'ArrowDown');
      await pressKey(root(), 'Tab');
      expect(isOptionListOpen(root())).toBe(false);
      expect(fixture.componentInstance.value()).toBe('2');
    });
  });

  describe('pointer', () => {
    it('toggles the list with a click on the control', async () => {
      await render();
      comboboxOf(root()).click();
      await fixture.whenStable();
      expect(isOptionListOpen(root())).toBe(true);
      comboboxOf(root()).click();
      await fixture.whenStable();
      expect(isOptionListOpen(root())).toBe(false);
    });

    it('focuses the control when the label is clicked', async () => {
      await render();
      root().querySelector('label')?.click();
      expect(document.activeElement).toBe(comboboxOf(root()));
    });
  });

  it('shows errors with a hidden "Error:" prefix and marks the control invalid', async () => {
    await render({ errors: ['Proficiency must be from 1 to 5.'] });
    expect(root().querySelector('.error')?.textContent).toBe(
      'Error: Proficiency must be from 1 to 5.',
    );
    expect(comboboxOf(root()).getAttribute('aria-invalid')).toBe('true');
    expect(comboboxOf(root()).getAttribute('aria-describedby')).toBe('skill-1-proficiency-error');
  });

  it('describes the control by its hint', async () => {
    await render({ hint: 'From 1 to 5.' });
    expect(comboboxOf(root()).getAttribute('aria-describedby')).toBe('skill-1-proficiency-hint');
    expect(comboboxOf(root()).hasAttribute('aria-invalid')).toBe(false);
  });

  it('moves focus to the control when focus() is called', async () => {
    await render();
    fixture.componentInstance.focus();
    expect(document.activeElement).toBe(comboboxOf(root()));
  });

  it('follows a value set by the parent (two-way binding)', async () => {
    await render({ placeholder: 'Select' });
    fixture.componentRef.setInput('value', '5');
    await fixture.whenStable();
    expect(comboboxOf(root()).textContent.trim()).toBe('Level 5');
  });

  it('shows new options while the list is open', async () => {
    await render({ value: '1' });
    await openOptionList(root());
    fixture.componentRef.setInput('options', [...proficiencies, { value: '6', label: 'Level 6' }]);
    await fixture.whenStable();
    expect(optionLabels(root())).toContain('Level 6');
  });

  it('says there is nothing to choose when it has no options and no placeholder', async () => {
    await render({ options: [] });
    await openOptionList(root());
    expect(root().querySelector('.empty')?.textContent).toBe('Nothing to choose');
    expect(optionLabels(root())).toEqual([]);
  });
});
