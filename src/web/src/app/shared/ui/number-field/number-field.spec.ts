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

  it('selects the text when focus(true) is called', async () => {
    await render({ value: '12.5' });

    fixture.componentInstance.focus(true);

    expect(input().selectionStart).toBe(0);
    expect(input().selectionEnd).toBe(4);
  });

  describe('stepper', () => {
    function button(name: string): HTMLButtonElement {
      return requireElement(root(), `button[aria-label="${name}"]`, HTMLButtonElement);
    }

    function press(key: string): KeyboardEvent {
      const event = new KeyboardEvent('keydown', { key, bubbles: true, cancelable: true });
      input().dispatchEvent(event);
      return event;
    }

    const limits = { min: 1, max: 60, value: '40' };

    it('is a spin button whose ARIA values follow the limits and the text', async () => {
      await render(limits);

      expect(input().getAttribute('role')).toBe('spinbutton');
      expect(input().getAttribute('aria-valuemin')).toBe('1');
      expect(input().getAttribute('aria-valuemax')).toBe('60');
      expect(input().getAttribute('aria-valuenow')).toBe('40');
    });

    it('has no ARIA value for text that is not a number, and no bounds when unset', async () => {
      await render({ value: 'abc' });

      expect(input().hasAttribute('aria-valuenow')).toBe(false);
      expect(input().hasAttribute('aria-valuemin')).toBe(false);
      expect(input().hasAttribute('aria-valuemax')).toBe(false);
    });

    it('puts the decrease button first, the input in the middle and the increase button last', async () => {
      await render(limits);

      const frame = requireElement(root(), '.input-frame', HTMLElement);
      const order = Array.from(frame.children).map(
        (child) => child.getAttribute('aria-label') ?? child.tagName,
      );

      expect(order).toEqual([
        'Decrease weekly capacity (hours)',
        'INPUT',
        'Increase weekly capacity (hours)',
      ]);
    });

    it('names the buttons after the action and the lower-cased label', async () => {
      await render(limits);

      expect(button('Decrease weekly capacity (hours)')).toBeTruthy();
      expect(button('Increase weekly capacity (hours)')).toBeTruthy();
    });

    it('gives each button a tooltip with its name, linked by aria-describedby', async () => {
      await render(limits);

      for (const name of ['Decrease weekly capacity (hours)', 'Increase weekly capacity (hours)']) {
        const tooltip = requireElement(button(name), '.visually-hidden', HTMLElement);

        expect(tooltip.textContent).toBe(name);
        expect(button(name).getAttribute('aria-describedby')).toBe(tooltip.id);
      }
    });

    it('keeps the buttons out of the tab order and keeps focus in the input on mousedown', async () => {
      await render(limits);
      const plus = button('Increase weekly capacity (hours)');

      const mousedown = new MouseEvent('mousedown', { bubbles: true, cancelable: true });
      plus.dispatchEvent(mousedown);

      expect(plus.tabIndex).toBe(-1);
      expect(button('Decrease weekly capacity (hours)').tabIndex).toBe(-1);
      expect(mousedown.defaultPrevented).toBe(true);
    });

    it('steps on click and emits one valueChange per click', async () => {
      await render({ ...limits, step: 5 });
      const changes: string[] = [];
      fixture.componentInstance.value.subscribe((text) => changes.push(text));

      button('Increase weekly capacity (hours)').click();
      await fixture.whenStable();
      button('Decrease weekly capacity (hours)').click();
      await fixture.whenStable();

      expect(changes).toEqual(['45', '40']);
      expect(input().value).toBe('40');
    });

    it('steps with ArrowUp and ArrowDown and keeps the caret from jumping', async () => {
      await render(limits);

      const up = press('ArrowUp');
      await fixture.whenStable();
      const afterUp = input().value;
      press('ArrowDown');
      press('ArrowDown');
      await fixture.whenStable();

      expect(up.defaultPrevented).toBe(true);
      expect(afterUp).toBe('41');
      expect(input().value).toBe('39');
    });

    it('does not step on other keys', async () => {
      await render(limits);

      const event = press('a');

      expect(event.defaultPrevented).toBe(false);
      expect(fixture.componentInstance.value()).toBe('40');
    });

    it('disables each button at its bound', async () => {
      await render({ ...limits, value: '1' });

      expect(button('Decrease weekly capacity (hours)').disabled).toBe(true);
      expect(button('Increase weekly capacity (hours)').disabled).toBe(false);

      fixture.componentInstance.value.set('60');
      await fixture.whenStable();

      expect(button('Decrease weekly capacity (hours)').disabled).toBe(false);
      expect(button('Increase weekly capacity (hours)').disabled).toBe(true);
    });

    it('keeps both buttons enabled for empty text, and an empty field fills the minimum', async () => {
      await render({ ...limits, value: '' });

      expect(button('Decrease weekly capacity (hours)').disabled).toBe(false);
      expect(button('Increase weekly capacity (hours)').disabled).toBe(false);

      button('Increase weekly capacity (hours)').click();

      expect(fixture.componentInstance.value()).toBe('1');
    });

    it('is read-only with both buttons disabled and arrow keys ignored', async () => {
      await render({ ...limits, readonly: true });

      const event = press('ArrowUp');

      expect(input().readOnly).toBe(true);
      expect(input().getAttribute('aria-readonly')).toBe('true');
      expect(button('Decrease weekly capacity (hours)').disabled).toBe(true);
      expect(button('Increase weekly capacity (hours)').disabled).toBe(true);
      expect(event.defaultPrevented).toBe(false);
      expect(fixture.componentInstance.value()).toBe('40');
    });
  });

  describe('width', () => {
    function charsVariable(): string {
      return (root().style.getPropertyValue('--number-field-chars') || '').trim();
    }

    it('sets --number-field-chars from chars', async () => {
      await render({ chars: 5 });

      expect(charsVariable()).toBe('5');
    });

    it('never goes below 2 characters', async () => {
      await render({ chars: 1 });

      expect(charsVariable()).toBe('2');
    });
  });
});
