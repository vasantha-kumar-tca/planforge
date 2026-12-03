import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { requireElement } from '../testing/dom.testing';
import { StackedBarChart } from './stacked-bar-chart';
import type { StackedBarRow } from './stacked-bar-row';

const INTAKE: StackedBarRow = {
  key: 'E1',
  label: 'Candidate intake',
  assignedHours: 100,
  unassignedHours: 50,
  skillGapHours: 50,
  totalHours: 200,
};
const SCHEDULING: StackedBarRow = {
  key: 'E2',
  label: 'Scheduling',
  assignedHours: 100,
  unassignedHours: 0,
  skillGapHours: 0,
  totalHours: 100,
};

function texts(elements: Iterable<Element>): string[] {
  return Array.from(elements).map((element) => element.textContent.replace(/\s+/g, ' ').trim());
}

describe('StackedBarChart', () => {
  let fixture: ComponentFixture<StackedBarChart>;
  let root: HTMLElement;

  async function render(rows: readonly StackedBarRow[], emptyMessage?: string): Promise<void> {
    fixture = TestBed.createComponent(StackedBarChart);
    fixture.componentRef.setInput('heading', 'Hours by epic');
    fixture.componentRef.setInput('rowHeading', 'Epic');
    fixture.componentRef.setInput('rows', rows);
    if (emptyMessage !== undefined) {
      fixture.componentRef.setInput('emptyMessage', emptyMessage);
    }
    await fixture.whenStable();
    root = fixture.nativeElement as HTMLElement;
  }

  function toggle(): HTMLButtonElement {
    return requireElement(root, 'button', HTMLButtonElement);
  }

  function tableWrap(): HTMLElement {
    return requireElement(root, '.table-wrap', HTMLElement);
  }

  it('shows the heading, a bar label and the printed total for each row', async () => {
    await render([INTAKE, SCHEDULING]);

    expect(root.querySelector('h3')?.textContent).toContain('Hours by epic');
    expect(texts(root.querySelectorAll('.bar-label'))).toEqual([
      'E1 Candidate intake',
      'E2 Scheduling',
    ]);
    expect(texts(root.querySelectorAll('.bar-value'))).toEqual(['200 h', '100 h']);
  });

  it('sizes segments against the longest bar and skips zero-hour segments', async () => {
    await render([INTAKE, SCHEDULING]);

    const first = Array.from(root.querySelectorAll('.bar-row')[0].querySelectorAll('.segment'));
    const second = Array.from(root.querySelectorAll('.bar-row')[1].querySelectorAll('.segment'));

    expect(first.map((segment) => segment.getAttribute('style'))).toEqual([
      'width: 50%;',
      'width: 25%;',
      'width: 25%;',
    ]);
    expect(second.map((segment) => segment.getAttribute('style'))).toEqual(['width: 50%;']);
  });

  it('lists in the legend only the segments that are drawn', async () => {
    await render([SCHEDULING]);

    expect(texts(root.querySelectorAll('.legend-item'))).toEqual(['Assigned']);
  });

  it('hides the bars from assistive technology and keeps the table visually hidden', async () => {
    await render([INTAKE]);

    expect(root.querySelector('.bars')?.getAttribute('aria-hidden')).toBe('true');
    expect(tableWrap().classList.contains('visually-hidden')).toBe(true);
    expect(root.querySelector('caption')?.textContent.trim()).toBe('Hours by epic');
    expect(texts(root.querySelectorAll('tbody tr th, tbody tr td'))).toEqual([
      'E1 Candidate intake',
      '100 h',
      '50 h',
      '50 h',
      '200 h',
    ]);
  });

  it('swaps the bars for the visible table when "Table view" is pressed', async () => {
    await render([INTAKE]);
    expect(toggle().getAttribute('aria-pressed')).toBe('false');

    toggle().click();
    await fixture.whenStable();

    expect(toggle().getAttribute('aria-pressed')).toBe('true');
    expect(root.querySelector('.bars')).toBeNull();
    expect(tableWrap().classList.contains('visually-hidden')).toBe(false);
    expect(fixture.componentInstance.tableView()).toBe(true);
    expect(root.querySelector('thead th')?.textContent.trim()).toBe('Epic');
  });

  it('shows the empty message and no toggle without rows', async () => {
    await render([], 'This plan has no tasks.');

    expect(root.querySelector('.empty')?.textContent).toContain('This plan has no tasks.');
    expect(root.querySelector('button')).toBeNull();
    expect(root.querySelector('table')).toBeNull();
  });

  it('marks the figure busy while updating', async () => {
    await render([INTAKE]);
    fixture.componentRef.setInput('busy', true);
    await fixture.whenStable();

    expect(root.querySelector('figure')?.getAttribute('aria-busy')).toBe('true');
  });

  it('renders the heading at the requested level', async () => {
    await render([INTAKE]);
    fixture.componentRef.setInput('headingLevel', 2);
    await fixture.whenStable();

    expect(root.querySelector('h2')?.textContent).toContain('Hours by epic');
  });

  it('names a bar by its label alone when the key is not shown', async () => {
    await render([INTAKE]);
    fixture.componentRef.setInput('showsKey', false);
    await fixture.whenStable();

    expect(texts(root.querySelectorAll('.bar-label'))).toEqual(['Candidate intake']);
    expect(texts(root.querySelectorAll('tbody th'))).toEqual(['Candidate intake']);
  });
});
