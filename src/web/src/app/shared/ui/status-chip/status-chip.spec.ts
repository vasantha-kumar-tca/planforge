import { Component, input } from '@angular/core';
import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { StatusChip, type StatusTone } from './status-chip';

@Component({
  imports: [StatusChip],
  template: `<rm-status-chip [label]="label()" [tone]="tone()" />`,
})
class Host {
  readonly label = input('Potential gap');
  readonly tone = input<StatusTone>('gap');
}

describe('StatusChip', () => {
  let fixture: ComponentFixture<Host>;
  let element: HTMLElement;

  beforeEach(async () => {
    fixture = TestBed.createComponent(Host);
    element = fixture.nativeElement as HTMLElement;
    await fixture.whenStable();
  });

  async function setTone(tone: StatusTone): Promise<void> {
    fixture.componentRef.setInput('tone', tone);
    await fixture.whenStable();
  }

  it('shows the words and, for the gap tone, a hidden warning icon', () => {
    expect(element.textContent.trim()).toBe('Potential gap');
    expect(element.querySelector('rm-status-chip')?.classList.contains('gap')).toBe(true);
    expect(element.querySelector('svg')?.getAttribute('aria-hidden')).toBe('true');
  });

  it('has an icon for success and danger but not for neutral', async () => {
    await setTone('success');
    expect(element.querySelector('svg')).not.toBeNull();

    await setTone('danger');
    expect(element.querySelector('svg')).not.toBeNull();

    await setTone('neutral');
    expect(element.querySelector('svg')).toBeNull();
    expect(element.textContent.trim()).toBe('Potential gap');
  });

  it('is not focusable', () => {
    expect(element.querySelector('[tabindex], button, a')).toBeNull();
  });
});
