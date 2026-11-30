import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { requireElement } from '../testing/dom.testing';
import { NumberField } from './number-field';

describe('NumberField', () => {
  let fixture: ComponentFixture<NumberField>;

  function root(): HTMLElement {
    return fixture.nativeElement as HTMLElement;
  }

  function input(): HTMLInputElement {
    return requireElement(root(), 'input', HTMLInputElement);
  }

  async function render(inputs: Record<string, unknown> = {}): Promise<void> {
    fixture = TestBed.createComponent(NumberField);
    fixture.componentRef.setInput('fieldId', 'weekly-capacity');
    fixture.componentRef.setInput('label', 'Weekly capacity (hours)');
    for (const [name, value] of Object.entries(inputs)) {
      fixture.componentRef.setInput(name, value);
    }
    await fixture.whenStable();
  }

  it('is a labelled text input with a decimal keypad, not type="number"', async () => {
    await render();

    expect(root().querySelector('label')?.htmlFor).toBe('weekly-capacity');
    expect(input().type).toBe('text');
    expect(input().getAttribute('inputmode')).toBe('decimal');
  });

  it('offers a numeric keypad when asked for whole numbers', async () => {
    await render({ inputMode: 'numeric' });

    expect(input().getAttribute('inputmode')).toBe('numeric');
  });

  it('links the hint and shows errors verbatim with a hidden "Error:" prefix', async () => {
    await render({
      hint: 'Up to 60 hours.',
      errors: ['Weekly capacity must be more than 0 and at most 60 hours.'],
    });

    expect(root().querySelector('.error')?.textContent).toBe(
      'Error: Weekly capacity must be more than 0 and at most 60 hours.',
    );
    expect(input().getAttribute('aria-invalid')).toBe('true');
    expect(input().getAttribute('aria-describedby')).toBe(
      'weekly-capacity-hint weekly-capacity-error',
    );
  });

  it('keeps the text as typed, so the owner can convert it', async () => {
    await render();

    input().value = '37,5';
    input().dispatchEvent(new Event('input'));

    expect(fixture.componentInstance.value()).toBe('37,5');
  });

  it('moves focus to the input when focus() is called', async () => {
    await render();

    fixture.componentInstance.focus();

    expect(document.activeElement).toBe(input());
  });
});
