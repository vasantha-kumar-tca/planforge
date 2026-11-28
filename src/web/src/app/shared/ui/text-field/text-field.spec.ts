import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { requireElement } from '../testing/dom.testing';
import { TextField } from './text-field';

describe('TextField', () => {
  let fixture: ComponentFixture<TextField>;

  function root(): HTMLElement {
    return fixture.nativeElement as HTMLElement;
  }

  function input(): HTMLInputElement {
    return requireElement(root(), 'input', HTMLInputElement);
  }

  async function render(inputs: Record<string, unknown> = {}): Promise<void> {
    fixture = TestBed.createComponent(TextField);
    fixture.componentRef.setInput('fieldId', 'member-name');
    fixture.componentRef.setInput('label', 'Name');
    for (const [name, value] of Object.entries(inputs)) {
      fixture.componentRef.setInput(name, value);
    }
    await fixture.whenStable();
  }

  it('labels the input with the label text', async () => {
    await render();

    const label = root().querySelector('label');

    expect(label?.textContent).toBe('Name');
    expect(label?.htmlFor).toBe('member-name');
    expect(input().id).toBe('member-name');
    expect(input().type).toBe('text');
  });

  it('has no description and is not invalid when there is no hint or error', async () => {
    await render();

    expect(input().hasAttribute('aria-describedby')).toBe(false);
    expect(input().hasAttribute('aria-invalid')).toBe(false);
  });

  it('links the hint to the input', async () => {
    await render({ hint: 'At most 100 characters.' });

    const hint = root().querySelector('.hint');

    expect(hint?.textContent).toBe('At most 100 characters.');
    expect(input().getAttribute('aria-describedby')).toBe(hint?.id);
  });

  it('shows each error with a hidden "Error:" prefix and marks the input invalid', async () => {
    await render({ hint: 'A hint.', errors: ['Enter a name.', 'Too short.'] });

    const errors = Array.from(root().querySelectorAll('.error'));

    expect(errors.map((error) => error.textContent)).toEqual([
      'Error: Enter a name.',
      'Error: Too short.',
    ]);
    expect(errors[0]?.querySelector('.visually-hidden')?.textContent).toBe('Error: ');
    expect(input().getAttribute('aria-invalid')).toBe('true');
    expect(input().getAttribute('aria-describedby')).toBe('member-name-hint member-name-error');
  });

  it('shows the value it is given', async () => {
    await render({ value: 'Rahul Mehta' });

    expect(input().value).toBe('Rahul Mehta');
  });

  it('updates its value when the user types', async () => {
    await render();

    input().value = 'Asha';
    input().dispatchEvent(new Event('input'));

    expect(fixture.componentInstance.value()).toBe('Asha');
  });

  it('moves focus to the input when focus() is called', async () => {
    await render();

    fixture.componentInstance.focus();

    expect(document.activeElement).toBe(input());
  });

  it('passes autocomplete to the input when given', async () => {
    await render({ autocomplete: 'off' });

    expect(input().getAttribute('autocomplete')).toBe('off');
  });

  it('points the input at a datalist when given a list id', async () => {
    await render({ listId: 'known-skills' });

    expect(input().getAttribute('list')).toBe('known-skills');
  });

  it('turns spell checking off only when asked to', async () => {
    await render({ spellcheck: false });

    expect(input().getAttribute('spellcheck')).toBe('false');
  });

  it('leaves spell checking and the list alone by default', async () => {
    await render({});

    expect(input().hasAttribute('spellcheck')).toBe(false);
    expect(input().hasAttribute('list')).toBe(false);
  });
});
