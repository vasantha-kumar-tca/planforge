import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { requireElement } from '../testing/dom.testing';
import { TextAreaField } from './text-area-field';

describe('TextAreaField', () => {
  let fixture: ComponentFixture<TextAreaField>;

  function root(): HTMLElement {
    return fixture.nativeElement as HTMLElement;
  }

  function area(): HTMLTextAreaElement {
    return requireElement(root(), 'textarea', HTMLTextAreaElement);
  }

  async function render(inputs: Record<string, unknown> = {}): Promise<void> {
    fixture = TestBed.createComponent(TextAreaField);
    fixture.componentRef.setInput('fieldId', 'paste');
    fixture.componentRef.setInput('label', 'Requirements text');
    for (const [name, value] of Object.entries(inputs)) {
      fixture.componentRef.setInput(name, value);
    }
    await fixture.whenStable();
  }

  it('is a labelled text area with 8 rows by default', async () => {
    await render();

    expect(root().querySelector('label')?.htmlFor).toBe('paste');
    expect(area().rows).toBe(8);
  });

  it('links the hint and the error', async () => {
    await render({ hint: 'Paste text.', errors: ['Paste the text first.'] });

    expect(area().getAttribute('aria-invalid')).toBe('true');
    expect(area().getAttribute('aria-describedby')).toBe('paste-hint paste-error');
  });

  it('keeps the text exactly as typed', async () => {
    await render();

    area().value = '  # Title\n\ntext  ';
    area().dispatchEvent(new Event('input'));

    expect(fixture.componentInstance.value()).toBe('  # Title\n\ntext  ');
  });

  it('moves focus to the text area when focus() is called', async () => {
    await render();

    fixture.componentInstance.focus();

    expect(document.activeElement).toBe(area());
  });

  it('has no length limit unless one is set, then limits what can be typed', async () => {
    await render();
    expect(area().hasAttribute('maxlength')).toBe(false);

    fixture.componentRef.setInput('maxLength', 500);
    await fixture.whenStable();

    expect(area().maxLength).toBe(500);
  });

  it('can be read-only, which keeps it focusable, or disabled', async () => {
    await render({ readOnly: true });
    expect(area().readOnly).toBe(true);
    expect(area().disabled).toBe(false);

    fixture.componentRef.setInput('readOnly', false);
    fixture.componentRef.setInput('disabled', true);
    await fixture.whenStable();

    expect(area().disabled).toBe(true);
  });
});
