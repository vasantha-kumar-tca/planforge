import { Component, signal, viewChild } from '@angular/core';
import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { type ChoiceOption } from './choice-option';
import { RadioGroup } from './radio-group';

const OPTIONS: readonly ChoiceOption[] = [
  { value: 'a', label: 'Entire pool', hint: 'Every member.' },
  { value: 'b', label: 'Teams', hint: 'No teams yet.', disabled: true },
  { value: 'c', label: 'Best technology', trailing: '3 members' },
];

@Component({
  imports: [RadioGroup],
  template: `
    <rm-radio-group legend="Plan with" [options]="options" [nestedFor]="nested()" [(value)]="value">
      <p class="inside">Nested content</p>
    </rm-radio-group>
  `,
})
class HostComponent {
  readonly options = OPTIONS;
  readonly value = signal('a');
  readonly nested = signal<string | null>('c');
  readonly group = viewChild.required(RadioGroup);
}

describe('RadioGroup', () => {
  let fixture: ComponentFixture<HostComponent>;

  function root(): HTMLElement {
    return fixture.nativeElement as HTMLElement;
  }

  function radios(): HTMLInputElement[] {
    return Array.from(root().querySelectorAll<HTMLInputElement>('input[type="radio"]'));
  }

  beforeEach(async () => {
    fixture = TestBed.createComponent(HostComponent);
    await fixture.whenStable();
  });

  it('is a fieldset named by its legend, with native radios and clickable labels', () => {
    expect(root().querySelector('fieldset > legend')?.textContent).toBe('Plan with');
    expect(radios()).toHaveLength(3);
    const first = radios().at(0);
    expect(first?.checked).toBe(true);
    expect(root().querySelector(`label[for="${first?.id ?? ''}"]`)?.textContent).toContain(
      'Entire pool',
    );
  });

  it('ties each hint to its radio and shows the trailing fact', () => {
    const describedBy = radios()[0]?.getAttribute('aria-describedby') ?? '';
    expect(root().querySelector(`[id="${describedBy}"]`)?.textContent).toBe('Every member.');
    expect(radios()[2]?.getAttribute('aria-describedby')).toBeNull();
    expect(root().textContent).toContain('3 members');
  });

  it('disables an option with the attribute, not only the look', () => {
    expect(radios()[1]?.disabled).toBe(true);
  });

  it('updates the value when the user picks another option', async () => {
    radios()[2]?.click();
    await fixture.whenStable();

    expect(fixture.componentInstance.value()).toBe('c');
    expect(radios()[2]?.checked).toBe(true);
  });

  it('shows the projected content right after the option named by nestedFor', async () => {
    const nested = root().querySelector('.nested');
    expect(nested?.textContent).toContain('Nested content');
    expect(nested?.previousElementSibling?.querySelector('input')?.value).toBe('c');

    fixture.componentInstance.nested.set(null);
    await fixture.whenStable();

    expect(root().querySelector('.nested')).toBeNull();
  });

  it('moves focus to the checked radio on request', () => {
    fixture.componentInstance.group().focusChecked();

    expect(document.activeElement).toBe(radios()[0]);
  });
});
