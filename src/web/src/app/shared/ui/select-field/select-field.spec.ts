import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { requireElement } from '../testing/dom.testing';
import { SelectField, type SelectOption } from './select-field';

const proficiencies: SelectOption[] = [1, 2, 3, 4, 5].map((level) => ({
  value: String(level),
  label: String(level),
}));

describe('SelectField', () => {
  let fixture: ComponentFixture<SelectField>;

  function root(): HTMLElement {
    return fixture.nativeElement as HTMLElement;
  }

  function select(): HTMLSelectElement {
    return requireElement(root(), 'select', HTMLSelectElement);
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

  it('labels the select and lists the options', async () => {
    await render();

    expect(root().querySelector('label')?.htmlFor).toBe('skill-1-proficiency');
    expect(Array.from(select().options).map((option) => option.text.trim())).toEqual([
      '1',
      '2',
      '3',
      '4',
      '5',
    ]);
  });

  it('offers a first option with an empty value when a placeholder is given', async () => {
    await render({ placeholder: 'Select' });

    const [first] = select().options;

    expect(first).toMatchObject({ text: 'Select', value: '', selected: true });
  });

  it('selects the option that matches the value', async () => {
    await render({ placeholder: 'Select', value: '4' });

    expect(select().value).toBe('4');
  });

  it('updates its value when the user chooses an option', async () => {
    await render({ placeholder: 'Select' });

    select().value = '2';
    select().dispatchEvent(new Event('change'));

    expect(fixture.componentInstance.value()).toBe('2');
  });

  it('shows errors with a hidden "Error:" prefix and marks the select invalid', async () => {
    await render({ errors: ['Proficiency must be from 1 to 5.'] });

    expect(root().querySelector('.error')?.textContent).toBe(
      'Error: Proficiency must be from 1 to 5.',
    );
    expect(select().getAttribute('aria-invalid')).toBe('true');
    expect(select().getAttribute('aria-describedby')).toBe('skill-1-proficiency-error');
  });

  it('moves focus to the select when focus() is called', async () => {
    await render();

    fixture.componentInstance.focus();

    expect(document.activeElement).toBe(select());
  });
});
