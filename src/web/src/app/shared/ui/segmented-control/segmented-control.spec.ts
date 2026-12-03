import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { SegmentedControl, type SegmentedOption } from './segmented-control';

const OPTIONS: readonly SegmentedOption[] = [
  { value: 'breakdown', label: 'Breakdown' },
  { value: 'charts', label: 'Charts' },
];

describe('SegmentedControl', () => {
  let fixture: ComponentFixture<SegmentedControl>;
  let changes: string[];

  beforeEach(async () => {
    changes = [];
    fixture = TestBed.createComponent(SegmentedControl);
    fixture.componentRef.setInput('label', 'Plan view');
    fixture.componentRef.setInput('options', OPTIONS);
    fixture.componentRef.setInput('value', 'breakdown');
    fixture.componentInstance.changed.subscribe((value) => changes.push(value));
    await fixture.whenStable();
  });

  function buttons(): HTMLButtonElement[] {
    return Array.from((fixture.nativeElement as HTMLElement).querySelectorAll('button'));
  }

  it('is a labelled group of buttons, the current one pressed', () => {
    const group = (fixture.nativeElement as HTMLElement).querySelector('[role="group"]');

    expect(group?.getAttribute('aria-label')).toBe('Plan view');
    expect(buttons().map((button) => button.textContent.trim())).toEqual(['Breakdown', 'Charts']);
    expect(buttons().map((button) => button.getAttribute('aria-pressed'))).toEqual([
      'true',
      'false',
    ]);
  });

  it('reports the choice and leaves the value to its owner', async () => {
    buttons()[1].click();
    await fixture.whenStable();

    expect(changes).toEqual(['charts']);
    expect(buttons()[0].getAttribute('aria-pressed')).toBe('true');
  });

  it('follows a changed value', async () => {
    fixture.componentRef.setInput('value', 'charts');
    await fixture.whenStable();

    expect(buttons().map((button) => button.getAttribute('aria-pressed'))).toEqual([
      'false',
      'true',
    ]);
  });
});
