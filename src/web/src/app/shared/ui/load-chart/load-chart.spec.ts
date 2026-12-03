import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { requireElement } from '../testing/dom.testing';
import { LoadChart } from './load-chart';
import type { LoadRow } from './load-row';

const ASHA: LoadRow = {
  memberId: 'm1',
  memberName: 'Asha Rao',
  assignedHours: 120,
  availableHours: 160,
  utilisationPercent: 75,
};
const BEN_PAST_AVAILABLE: LoadRow = {
  memberId: 'm2',
  memberName: 'Ben Ode',
  assignedHours: 200,
  availableHours: 100,
  utilisationPercent: 200,
};
const NO_HOURS: LoadRow = {
  memberId: 'm3',
  memberName: null,
  assignedHours: 8,
  availableHours: 0,
  utilisationPercent: null,
};

function texts(elements: Iterable<Element>): string[] {
  return Array.from(elements).map((element) => element.textContent.replace(/\s+/g, ' ').trim());
}

describe('LoadChart', () => {
  let fixture: ComponentFixture<LoadChart>;
  let root: HTMLElement;

  async function render(rows: readonly LoadRow[], emptyMessage?: string): Promise<void> {
    fixture = TestBed.createComponent(LoadChart);
    fixture.componentRef.setInput('heading', 'People load');
    fixture.componentRef.setInput('rows', rows);
    if (emptyMessage !== undefined) {
      fixture.componentRef.setInput('emptyMessage', emptyMessage);
    }
    await fixture.whenStable();
    root = fixture.nativeElement as HTMLElement;
  }

  it('prints each person with assigned of available hours and utilisation', async () => {
    await render([ASHA, BEN_PAST_AVAILABLE, NO_HOURS]);

    expect(texts(root.querySelectorAll('.bar-value'))).toEqual([
      '120 of 160 h · 75%',
      '200 of 100 h · 200%',
      '8 h · No available hours',
    ]);
    expect(texts(root.querySelectorAll('.bar-label'))).toEqual([
      'Asha Rao',
      'Ben Ode',
      'Former member',
    ]);
  });

  it('draws the assigned bar and the capacity marker against the largest value', async () => {
    await render([ASHA, BEN_PAST_AVAILABLE]);

    const track = root.querySelectorAll('.track')[0];
    expect(track.querySelector('.load')?.getAttribute('style')).toBe('width: 60%;');
    expect(track.querySelector('.marker')?.getAttribute('style')).toBe('left: 80%;');
  });

  it('keeps the full table in the DOM, visually hidden, without any capacity verdict', async () => {
    await render([ASHA, BEN_PAST_AVAILABLE]);

    expect(root.querySelector('.bars')?.getAttribute('aria-hidden')).toBe('true');
    expect(
      requireElement(root, '.table-wrap', HTMLElement).classList.contains('visually-hidden'),
    ).toBe(true);
    expect(texts(root.querySelectorAll('thead th'))).toEqual([
      'Person',
      'Assigned',
      'Available',
      'Utilisation',
    ]);
    expect(
      texts(root.querySelectorAll('tbody tr:nth-child(2) th, tbody tr:nth-child(2) td')),
    ).toEqual(['Ben Ode', '200 h', '100 h', '200%']);
  });

  it('shows the table instead of the bars when "Table view" is pressed', async () => {
    await render([ASHA]);
    const toggle = requireElement(root, 'button', HTMLButtonElement);

    toggle.click();
    await fixture.whenStable();

    expect(toggle.getAttribute('aria-pressed')).toBe('true');
    expect(root.querySelector('.bars')).toBeNull();
    expect(
      requireElement(root, '.table-wrap', HTMLElement).classList.contains('visually-hidden'),
    ).toBe(false);
  });

  it('shows the empty message and no toggle without people', async () => {
    await render([], 'No people in the resource pool.');

    expect(root.querySelector('.empty')?.textContent).toContain('No people in the resource pool.');
    expect(root.querySelector('button')).toBeNull();
  });
});
