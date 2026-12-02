import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { requireElement } from '../../../../shared/ui/testing/dom.testing';
import { setViewport } from '../../../../shared/ui/testing/viewport.testing';
import { type EstimateChangeRequest, type PlanTask } from '../../models/plan.model';
import { planVersion } from '../../testing/planning.testing';
import { TaskBreakdownComponent } from './task-breakdown.component';

interface Inputs {
  tasks?: readonly PlanTask[];
  editingTaskId?: string | null;
  saving?: boolean;
  reloading?: boolean;
  fieldError?: string | null;
}

describe('TaskBreakdownComponent', () => {
  let fixture: ComponentFixture<TaskBreakdownComponent>;
  let root: HTMLElement;

  async function render(inputs: Inputs = {}): Promise<void> {
    fixture = TestBed.createComponent(TaskBreakdownComponent);
    fixture.componentRef.setInput('tasks', planVersion().tasks);
    fixture.componentRef.setInput('versionNumber', 1);
    fixture.componentRef.setInput('maxTaskHours', 80);
    for (const [name, value] of Object.entries(inputs)) {
      fixture.componentRef.setInput(name, value);
    }
    root = fixture.nativeElement as HTMLElement;
    document.body.append(root);
    await fixture.whenStable();
  }

  afterEach(() => {
    document.body.replaceChildren();
    setViewport('narrow');
  });

  function field(): HTMLInputElement {
    return requireElement(root, '#hours-field', HTMLInputElement);
  }

  function type(value: string): void {
    field().value = value;
    field().dispatchEvent(new Event('input'));
  }

  function press(key: string): void {
    field().dispatchEvent(new KeyboardEvent('keydown', { key }));
  }

  function editButton(taskId: string): HTMLButtonElement {
    return requireElement(root, `[data-edit="${taskId}"]`, HTMLButtonElement);
  }

  function buttonLabelled(label: string): HTMLButtonElement {
    return requireElement(root, `button[aria-label="${label}"]`, HTMLButtonElement);
  }

  describe('as a table', () => {
    beforeEach(() => {
      setViewport('wide');
    });

    it('shows the tasks in the API order under a caption and column headers', async () => {
      await render();

      expect(requireElement(root, 'caption', HTMLElement).textContent).toContain(
        'Task breakdown, plan version 1',
      );
      expect(
        Array.from(root.querySelectorAll('thead th')).map((th) => th.textContent.trim()),
      ).toEqual(['ID', 'Task', 'Skill', 'Depends on', 'Hours', 'Assigned to', 'Edit']);
      expect(
        Array.from(root.querySelectorAll('tbody th[scope="row"]')).map((th) => th.textContent),
      ).toEqual(['T1', 'T2', 'T3']);
      expect(root.querySelector('.cards')).toBeNull();
    });

    it('marks a task with more than one assignment as Split and lists each person', async () => {
      await render();

      const rows = root.querySelectorAll('tbody tr');
      expect(rows[0].textContent).not.toContain('Split');
      expect(rows[1].textContent).toContain('Split');
      expect(rows[1].textContent).toContain('Anna Berg 12 h');
      expect(rows[1].textContent).toContain('Ben Cole 8 h');
    });

    it('says Unassigned in words with the reason', async () => {
      await render();

      const row = root.querySelectorAll('tbody tr')[2];
      expect(row.textContent).toContain('Unassigned');
      expect(row.textContent).toContain('No qualified person in the pool');
    });

    it('shows dependencies as id and title of other tasks, or None', async () => {
      await render();

      const rows = root.querySelectorAll('tbody tr');
      expect(rows[0].querySelectorAll('td')[2].textContent.trim()).toBe('None');
      expect(rows[2].querySelectorAll('td')[2].textContent).toContain('T1 Set up the database');
      expect(rows[2].querySelectorAll('td')[2].textContent).toContain('T2 Build the API');
    });

    it('names the task in each Edit button', async () => {
      await render();

      expect(editButton('T2').getAttribute('aria-label')).toBe(
        'Edit estimate for T2 Build the API',
      );
    });
  });

  describe('as cards', () => {
    it('stacks one card per task with the same facts', async () => {
      await render();

      expect(root.querySelector('table')).toBeNull();
      const cards = root.querySelectorAll('.card');
      expect(cards).toHaveLength(3);
      expect(requireElement(root, '.cards', HTMLElement).getAttribute('aria-label')).toBe(
        'Task breakdown, plan version 1',
      );
      expect(cards[1].textContent).toContain('Split');
      expect(cards[2].textContent).toContain('Unassigned');
    });
  });

  describe('breakpoint', () => {
    it.each(['narrow', 'medium'] as const)('shows cards at the %s viewport', async (viewport) => {
      setViewport(viewport);
      await render();

      expect(root.querySelector('table')).toBeNull();
      expect(root.querySelectorAll('.card')).toHaveLength(3);
    });

    it('shows the table from 960px', async () => {
      setViewport('wide');
      await render();

      expect(root.querySelector('table')).not.toBeNull();
      expect(root.querySelector('.cards')).toBeNull();
    });
  });

  describe('editing hours', () => {
    beforeEach(() => {
      setViewport('wide');
    });

    it('opens a labelled field with the current value, focused', async () => {
      await render({ editingTaskId: 'T2' });

      expect(field().value).toBe('20');
      expect(root.querySelector('label[for="hours-field"]')?.textContent).toBe('Hours');
      expect(field().getAttribute('aria-label')).toBe('Estimated hours for T2 Build the API');
      expect(field().getAttribute('aria-describedby')).toBe('hours-hint');
      expect(field().getAttribute('aria-invalid')).toBeNull();
      expect(root.querySelector('#hours-hint')?.textContent).toBe('Enter hours above 0, up to 80.');
      expect(document.activeElement).toBe(field());
    });

    it('sends the typed number when Save is pressed', async () => {
      await render({ editingTaskId: 'T2' });
      const saved: EstimateChangeRequest[] = [];
      fixture.componentInstance.estimateSaved.subscribe((change) => saved.push(change));

      type(' 24 ');
      buttonLabelled('Save estimate for T2').click();

      expect(saved).toEqual([{ taskId: 'T2', estimatedHours: 24 }]);
    });

    it('refuses text that is not a number, sends nothing and refocuses the field', async () => {
      await render({ editingTaskId: 'T2' });
      const saved: EstimateChangeRequest[] = [];
      fixture.componentInstance.estimateSaved.subscribe((change) => saved.push(change));
      buttonLabelled('Save estimate for T2').focus();

      type('abc');
      buttonLabelled('Save estimate for T2').click();
      await fixture.whenStable();

      expect(root.querySelector('#hours-error')?.textContent).toContain('Enter a number of hours.');
      expect(field().getAttribute('aria-invalid')).toBe('true');
      expect(field().getAttribute('aria-describedby')).toBe('hours-hint hours-error');
      expect(document.activeElement).toBe(field());
      expect(saved).toEqual([]);
    });

    it('leaves the positive, maximum and precision rules to the API', async () => {
      await render({ editingTaskId: 'T2' });
      const saved: EstimateChangeRequest[] = [];
      fixture.componentInstance.estimateSaved.subscribe((change) => saved.push(change));

      for (const text of ['0', '1.234', '500']) {
        type(text);
        press('Enter');
      }

      expect(saved.map((change) => change.estimatedHours)).toEqual([0, 1.234, 500]);
      expect(root.querySelector('#hours-error')).toBeNull();
    });

    it('moves focus back to the field on request, so an API message is read', async () => {
      await render({ editingTaskId: 'T2' });
      buttonLabelled('Save estimate for T2').focus();

      fixture.componentRef.setInput('fieldError', 'Hours must be above 0 and at most 80.');
      fixture.componentInstance.focusHoursField();
      await fixture.whenStable();

      expect(document.activeElement).toBe(field());
      expect(field().getAttribute('aria-describedby')).toBe('hours-hint hours-error');
    });

    it('clears the message when the user types again', async () => {
      await render({ editingTaskId: 'T2' });
      type('');
      press('Enter');
      await fixture.whenStable();

      type('12');
      await fixture.whenStable();

      expect(root.querySelector('#hours-error')).toBeNull();
      expect(field().getAttribute('aria-invalid')).toBeNull();
    });

    it('saves with Enter', async () => {
      await render({ editingTaskId: 'T2' });
      const saved: EstimateChangeRequest[] = [];
      fixture.componentInstance.estimateSaved.subscribe((change) => saved.push(change));

      type('30');
      press('Enter');

      expect(saved).toEqual([{ taskId: 'T2', estimatedHours: 30 }]);
    });

    it('cancels with Escape and with Cancel, and returns focus to the Edit button', async () => {
      await render({ editingTaskId: 'T2' });
      let cancelled = 0;
      fixture.componentInstance.editCancelled.subscribe(() => cancelled++);

      press('Escape');
      buttonLabelled('Cancel editing T2').click();
      fixture.componentRef.setInput('editingTaskId', null);
      await fixture.whenStable();

      expect(cancelled).toBe(2);
      expect(document.activeElement).toBe(editButton('T2'));
    });

    it('makes Edit unavailable while the plan reloads', async () => {
      await render({ reloading: true });
      const started: string[] = [];
      fixture.componentInstance.editStarted.subscribe((taskId) => started.push(taskId));

      editButton('T1').click();

      expect(editButton('T1').getAttribute('aria-disabled')).toBe('true');
      expect(started).toEqual([]);
    });

    it('asks to edit when Edit is pressed', async () => {
      await render();
      const started: string[] = [];
      fixture.componentInstance.editStarted.subscribe((taskId) => started.push(taskId));

      editButton('T1').click();

      expect(started).toEqual(['T1']);
    });

    it('shows the API message under the field and links it to the field', async () => {
      await render({ editingTaskId: 'T2', fieldError: 'Hours must be above 0 and at most 80.' });

      expect(field().getAttribute('aria-invalid')).toBe('true');
      expect(field().getAttribute('aria-describedby')).toBe('hours-hint hours-error');
      expect(root.querySelector('#hours-error')?.textContent).toContain(
        'Hours must be above 0 and at most 80.',
      );
    });

    it('locks the field and ignores Enter and Escape while saving', async () => {
      await render({ editingTaskId: 'T2', saving: true });
      const saved: EstimateChangeRequest[] = [];
      let cancelled = 0;
      fixture.componentInstance.estimateSaved.subscribe((change) => saved.push(change));
      fixture.componentInstance.editCancelled.subscribe(() => cancelled++);

      press('Enter');
      press('Escape');

      expect(field().readOnly).toBe(true);
      expect(field().getAttribute('aria-disabled')).toBe('true');
      expect(root.textContent).toContain('Saving…');
      expect(saved).toEqual([]);
      expect(cancelled).toBe(0);
    });

    it('lets the Save button be named by its busy text while saving, and by the row otherwise', async () => {
      await render({ editingTaskId: 'T2' });
      const save = (): HTMLButtonElement =>
        requireElement(root, '.editor-actions button', HTMLButtonElement);

      expect(save().getAttribute('aria-label')).toContain('T2');

      fixture.componentRef.setInput('saving', true);
      await fixture.whenStable();

      expect(save().hasAttribute('aria-label')).toBe(false);
      expect(save().textContent).toContain('Saving…');
    });

    it('works in the card layout too', async () => {
      setViewport('narrow');
      await render({ editingTaskId: 'T1' });

      expect(root.querySelector('.card #hours-field')).not.toBeNull();
    });
  });

  describe('without tasks', () => {
    it('says so and offers the next step', async () => {
      await render({ tasks: [] });

      expect(root.textContent).toContain('This plan has no tasks.');
      expect(root.textContent).toContain('Use Start new run above.');
      expect(root.querySelector('table')).toBeNull();
    });
  });
});
