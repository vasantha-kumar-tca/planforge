import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { requireElement } from '../testing/dom.testing';
import { describedByOf, errorIdOf, FieldShell, hintIdOf, labelIdOf } from './field-shell';

describe('field ids', () => {
  it('derives the label, hint and error ids from the field id', () => {
    expect(labelIdOf('name')).toBe('name-label');
    expect(hintIdOf('name')).toBe('name-hint');
    expect(errorIdOf('name')).toBe('name-error');
  });

  it.each([
    [false, false, null],
    [true, false, 'name-hint'],
    [false, true, 'name-error'],
    [true, true, 'name-hint name-error'],
  ])('describedByOf(hint %s, errors %s) is %s', (hasHint, hasErrors, expected) => {
    expect(describedByOf('name', hasHint, hasErrors)).toBe(expected);
  });
});

describe('FieldShell label', () => {
  let fixture: ComponentFixture<FieldShell>;

  function label(): HTMLLabelElement {
    return requireElement(fixture.nativeElement as HTMLElement, 'label', HTMLLabelElement);
  }

  async function render(labelFor?: boolean): Promise<void> {
    fixture = TestBed.createComponent(FieldShell);
    fixture.componentRef.setInput('fieldId', 'name');
    fixture.componentRef.setInput('label', 'Name');
    if (labelFor !== undefined) {
      fixture.componentRef.setInput('labelFor', labelFor);
    }
    await fixture.whenStable();
  }

  it('gives the label an id and points it at the control', async () => {
    await render();
    expect(label().id).toBe('name-label');
    expect(label().htmlFor).toBe('name');
  });

  it('drops "for" when the control cannot be labelled', async () => {
    await render(false);

    expect(label().hasAttribute('for')).toBe(false);
  });
});
