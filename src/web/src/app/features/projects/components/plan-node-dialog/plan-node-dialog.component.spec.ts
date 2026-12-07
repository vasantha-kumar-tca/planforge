import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { type PlanSelection, selectionOf } from '../../data-access/plan-selection';
import { toTaskRows } from '../../data-access/task-row-view';
import { planVersion } from '../../testing/planning.testing';
import { PlanNodeDialogComponent } from './plan-node-dialog.component';

function selection(key: string): PlanSelection | null {
  const plan = planVersion();
  const tasks = new Map(toTaskRows(plan.tasks).map((task) => [task.taskId, task]));
  const stories = new Map(
    plan.epics.flatMap((epic) =>
      epic.stories.map((story) => [story.storyId, { story, epic }] as const),
    ),
  );
  return selectionOf(key, tasks, stories, new Map(plan.epics.map((epic) => [epic.epicId, epic])));
}

describe('PlanNodeDialogComponent', () => {
  let fixture: ComponentFixture<PlanNodeDialogComponent>;
  let root: HTMLElement;
  let closed: number;
  let navigated: string[];
  let edits: string[];

  async function render(inputs: Record<string, unknown>): Promise<void> {
    fixture = TestBed.createComponent(PlanNodeDialogComponent);
    fixture.componentRef.setInput('itemId', 'T2');
    fixture.componentRef.setInput('versionNumber', 3);
    fixture.componentRef.setInput('maxTaskHours', 80);
    fixture.componentRef.setInput('open', true);
    for (const [name, value] of Object.entries(inputs)) {
      fixture.componentRef.setInput(name, value);
    }
    closed = 0;
    navigated = [];
    edits = [];
    fixture.componentInstance.closed.subscribe(() => closed++);
    fixture.componentInstance.navigated.subscribe((key) => navigated.push(key));
    fixture.componentInstance.editStarted.subscribe((key) => edits.push(key));
    root = fixture.nativeElement as HTMLElement;
    document.body.append(root);
    await fixture.whenStable();
  }

  afterEach(() => {
    document.body.replaceChildren();
  });

  /** A button of the footer, where the dialog's actions are. */
  function button(label: string): HTMLButtonElement | undefined {
    return Array.from(root.querySelectorAll<HTMLButtonElement>('footer button')).find(
      (candidate) => candidate.textContent.trim() === label,
    );
  }

  it('is named after the open task, with its breadcrumb and footer buttons', async () => {
    await render({ selection: selection('T2') });

    expect(root.querySelector('h2')?.textContent.trim()).toBe('Task T2 Build the API');
    expect(root.querySelectorAll('.crumbs button')).toHaveLength(2);
    expect(button('Edit estimate')).toBeDefined();
    expect(root.querySelector('rm-pin-control')).not.toBeNull();
    expect(button('Close')).toBeDefined();
  });

  it('has no Edit estimate or pin on a story, and one breadcrumb to its epic', async () => {
    await render({ selection: selection('S1.2'), itemId: 'S1.2' });

    expect(root.querySelector('rm-story-details')).not.toBeNull();
    expect(button('Edit estimate')).toBeUndefined();
    expect(root.querySelector('rm-pin-control')).toBeNull();
    expect(root.querySelectorAll('.crumbs button')).toHaveLength(1);
  });

  it('asks to move to the story from the breadcrumb', async () => {
    await render({ selection: selection('T2') });

    root.querySelectorAll<HTMLButtonElement>('.crumbs button')[1].click();

    expect(navigated).toEqual(['S1.2']);
  });

  it('asks to close from the Close button and the header button', async () => {
    await render({ selection: selection('T2') });

    button('Close')?.click();
    root.querySelector<HTMLButtonElement>('[aria-label="Close details"]')?.click();

    expect(closed).toBe(2);
  });

  it('asks to edit the task, and cannot start another edit while editing', async () => {
    await render({ selection: selection('T2') });
    button('Edit estimate')?.click();
    expect(edits).toEqual(['T2']);

    fixture.componentRef.setInput('editing', true);
    await fixture.whenStable();

    expect(button('Edit estimate')?.getAttribute('aria-disabled')).toBe('true');
  });

  it('names the open task when the hours editor saves', async () => {
    await render({ selection: selection('T2'), editing: true });
    const saved: unknown[] = [];
    fixture.componentInstance.estimateSaved.subscribe((change) => saved.push(change));
    const field = root.querySelector<HTMLInputElement>('#hours-field');
    if (field === null) {
      throw new Error('The hours field is missing.');
    }
    field.value = '12';
    field.dispatchEvent(new Event('input'));
    field.dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter' }));

    expect(saved).toEqual([{ taskId: 'T2', estimatedHours: 12 }]);
  });

  it('says the item is gone when the plan version does not have it', async () => {
    await render({ selection: null });

    expect(root.textContent).toContain('T2 is not in plan version 3.');
  });

  it('notes that the filters hide the open task in the tree', async () => {
    await render({ selection: selection('T2'), hiddenByFilters: true });

    expect(root.textContent).toContain(
      'T2 no longer matches the filters. It is hidden in the tree.',
    );
  });

  it('marks the body busy and the footer buttons unavailable while a version loads', async () => {
    await render({ selection: selection('T2'), busy: true });

    expect(root.querySelector('.content')?.getAttribute('aria-busy')).toBe('true');
    expect(button('Close')?.getAttribute('aria-disabled')).toBe('true');
  });

  it('keeps its own status region for the messages the page announces', async () => {
    await render({ selection: selection('T2'), statusText: 'Estimate saved.' });

    expect(root.querySelector('[role="status"]')?.textContent).toBe('Estimate saved.');
  });

  it('puts focus on the new title when the dialog moves to another node', async () => {
    await render({ selection: selection('T2') });

    fixture.componentRef.setInput('selection', selection('S1.2'));
    fixture.componentRef.setInput('itemId', 'S1.2');
    await fixture.whenStable();

    expect(document.activeElement).toBe(root.querySelector('h2'));
  });

  it('offers no Edit estimate or pin on an older version and says it is read-only', async () => {
    await render({ selection: selection('T2'), readOnly: true });

    expect(button('Edit estimate')).toBeUndefined();
    expect(root.querySelector('rm-pin-control')).toBeNull();
    expect(root.querySelector('.read-only-note')?.textContent.trim()).toBe(
      'Read-only: this is version 3.',
    );
    expect(button('Close')).toBeDefined();
  });
});
