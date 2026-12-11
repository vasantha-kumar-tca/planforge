import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { CheckboxList } from './checkbox-list';
import { type ChoiceOption } from './choice-option';

const OPTIONS: readonly ChoiceOption[] = [
  { value: 'p', label: 'Payments', trailing: '3 members' },
  { value: 'm', label: 'Mobile' },
  { value: 'x', label: 'Platform', hint: 'No members', disabled: true },
];

describe('CheckboxList', () => {
  let fixture: ComponentFixture<CheckboxList>;

  function root(): HTMLElement {
    return fixture.nativeElement as HTMLElement;
  }

  function boxes(): HTMLInputElement[] {
    return Array.from(root().querySelectorAll<HTMLInputElement>('input[type="checkbox"]'));
  }

  beforeEach(async () => {
    fixture = TestBed.createComponent(CheckboxList);
    fixture.componentRef.setInput('legend', 'Teams');
    fixture.componentRef.setInput('options', OPTIONS);
    await fixture.whenStable();
  });

  it('is a fieldset named by its legend with a native checkbox per option', () => {
    expect(root().querySelector('fieldset > legend')?.textContent).toBe('Teams');
    expect(boxes()).toHaveLength(3);
    expect(root().textContent).toContain('3 members');
  });

  it('keeps the legend for assistive technology only when asked', async () => {
    fixture.componentRef.setInput('legendHidden', true);
    await fixture.whenStable();

    expect(root().querySelector('legend')?.classList.contains('visually-hidden')).toBe(true);
  });

  it('checks the options named in values', async () => {
    fixture.componentRef.setInput('values', ['m']);
    await fixture.whenStable();

    expect(boxes().map((box) => box.checked)).toEqual([false, true, false]);
  });

  it('adds and removes a value as the user checks and unchecks', async () => {
    boxes()[0]?.click();
    boxes()[1]?.click();
    await fixture.whenStable();
    expect(fixture.componentInstance.values()).toEqual(['p', 'm']);

    boxes()[0]?.click();
    await fixture.whenStable();
    expect(fixture.componentInstance.values()).toEqual(['m']);
  });

  it('disables an option and describes it with its visible reason', () => {
    const platform = boxes().at(2);
    expect(platform?.disabled).toBe(true);
    const reasonId = platform?.getAttribute('aria-describedby') ?? '';
    expect(root().querySelector(`[id="${reasonId}"]`)?.textContent).toBe('No members');
  });

  it('shows group errors with a hidden "Error:" prefix and marks the inputs invalid', async () => {
    fixture.componentRef.setInput('errors', ['Pick one.']);
    await fixture.whenStable();

    expect(root().querySelector('.error')?.textContent).toBe('Error: Pick one.');
    expect(boxes()[0]?.getAttribute('aria-invalid')).toBe('true');
  });
});
