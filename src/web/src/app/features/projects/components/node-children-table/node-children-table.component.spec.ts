import { TestBed } from '@angular/core/testing';
import { type ChildRowView } from '../../data-access/plan-node-details';
import { NodeChildrenTableComponent } from './node-children-table.component';

const ROWS: readonly ChildRowView[] = [
  { key: 'S1.1', name: 'S1.1 Data', who: ['Anna Berg'], tasks: '2', hours: '16 h', status: '' },
  {
    key: 'S1.2',
    name: 'S1.2 Services',
    who: ['No owner'],
    tasks: '1',
    hours: '8 h',
    status: '1 unassigned',
  },
];

describe('NodeChildrenTableComponent', () => {
  async function render(
    rows: readonly ChildRowView[],
    showsTaskCount = false,
  ): Promise<{ root: HTMLElement; opened: string[] }> {
    const fixture = TestBed.createComponent(NodeChildrenTableComponent);
    fixture.componentRef.setInput('rows', rows);
    fixture.componentRef.setInput('heading', 'Stories in this epic');
    fixture.componentRef.setInput('nameHeading', 'Story');
    fixture.componentRef.setInput('whoHeading', 'Owner');
    fixture.componentRef.setInput('emptyText', 'No stories match the filters in this epic.');
    fixture.componentRef.setInput('showsTaskCount', showsTaskCount);
    const opened: string[] = [];
    fixture.componentInstance.opened.subscribe((key) => opened.push(key));
    await fixture.whenStable();
    return { root: fixture.nativeElement as HTMLElement, opened };
  }

  it('is a table named by an h3 heading, with a row per child', async () => {
    const { root } = await render(ROWS);
    const heading = root.querySelector('h3');

    expect(heading?.textContent.trim()).toBe('Stories in this epic');
    expect(root.querySelector('table')?.getAttribute('aria-labelledby')).toBe(heading?.id);
    expect(root.querySelector('caption')).toBeNull();
    expect(root.querySelectorAll('tbody tr')).toHaveLength(2);
    expect(root.textContent).toContain('1 unassigned');
  });

  it('keeps its table roles, which the stacked layout below 600px would otherwise drop', async () => {
    const { root } = await render(ROWS);

    expect(root.querySelector('table')?.getAttribute('role')).toBe('table');
    expect(root.querySelectorAll('[role="rowgroup"]')).toHaveLength(2);
    expect(root.querySelectorAll('[role="row"]')).toHaveLength(3);
    expect(root.querySelectorAll('[role="columnheader"]')).toHaveLength(4);
    expect(root.querySelectorAll('tbody [role="cell"]')).toHaveLength(6);
  });

  it('lists each person of a split task on a line of its own', async () => {
    const split: ChildRowView = {
      key: 'T3',
      name: 'T3 Build',
      who: ['Anna Berg 8 h', 'Ben Cole 8 h'],
      tasks: '',
      hours: '16 h',
      status: 'Split',
    };
    const { root } = await render([split]);

    const lines = Array.from(root.querySelectorAll('tbody td .line'), (line) => line.textContent);
    expect(lines).toEqual(['Anna Berg 8 h', 'Ben Cole 8 h']);
  });

  it('shows the task count column only for stories', async () => {
    expect((await render(ROWS, true)).root.querySelectorAll('thead th')).toHaveLength(5);
    expect((await render(ROWS, false)).root.querySelectorAll('thead th')).toHaveLength(4);
  });

  it('asks to open a child from its name', async () => {
    const { root, opened } = await render(ROWS);

    root.querySelectorAll<HTMLButtonElement>('tbody button')[1].click();

    expect(opened).toEqual(['S1.2']);
  });

  it('says so instead of showing an empty table', async () => {
    const { root } = await render([]);

    expect(root.querySelector('table')).toBeNull();
    expect(root.querySelector('h3')?.textContent.trim()).toBe('Stories in this epic');
    expect(root.textContent).toContain('No stories match the filters in this epic.');
  });
});
