import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { requireElement } from '../../../../shared/ui/testing/dom.testing';
import { type EstimateChangeRequest, type PlanTask } from '../../models/plan.model';
import { planVersion } from '../../testing/planning.testing';
import { TaskTableComponent } from './task-table.component';

interface Inputs {
  tasks?: readonly PlanTask[];
  editingTaskId?: string | null;
  saving?: boolean;
  reloading?: boolean;
  fieldError?: string | null;
  selectedTaskId?: string | null;
  panelId?: string | null;
}

describe('TaskTableComponent', () => {
  let fixture: ComponentFixture<TaskTableComponent>;
  let root: HTMLElement;

  async function render(inputs: Inputs = {}): Promise<void> {
    fixture = TestBed.createComponent(TaskTableComponent);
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

  function taskButton(taskId: string): HTMLButtonElement {
    return requireElement(root, `[data-task="${taskId}"]`, HTMLButtonElement);
  }

  function buttonLabelled(label: string): HTMLButtonElement {
    return requireElement(root, `button[aria-label="${label}"]`, HTMLButtonElement);
  }

  describe('the table', () => {
    it('shows the tasks in the API order under a caption and column headers', async () => {
      await render();

      expect(requireElement(root, 'caption', HTMLElement).textContent).toContain(
        'Task breakdown, plan version 1',
      );
      expect(
        Array.from(root.querySelectorAll('thead th')).map((th) => th.textContent.trim()),
      ).toEqual(['Task', 'Layer', 'Assignee', 'Hours', 'Status', 'Actions']);
      expect(
        Array.from(root.querySelectorAll('tbody th[scope="row"]')).map((th) =>
          th.textContent.replace(/\s+/g, ' ').trim(),
        ),
      ).toEqual(['T1 Set up the database', 'T2 Build the API', 'T3 Design the dashboard']);
    });

    it('carries explicit table roles so the grid layout keeps its semantics', async () => {
      await render();

      expect(root.querySelector('table')?.getAttribute('role')).toBe('table');
      expect(root.querySelectorAll('tbody tr[role="row"]')).toHaveLength(3);
      expect(root.querySelectorAll('tbody th[role="rowheader"]')).toHaveLength(3);
      expect(root.querySelectorAll('tbody td[role="cell"]').length).toBeGreaterThan(0);
    });

    it('shows layer, assignees and hours of each task', async () => {
      await render();

      const rows = root.querySelectorAll('tbody tr');
      expect(rows[1].textContent).toContain('Backend');
      expect(rows[1].textContent).toContain('Anna Berg 12 h');
      expect(rows[1].textContent).toContain('Ben Cole 8 h');
      expect(rows[1].textContent).toContain('20 h');
    });

    it('shows a Split chip for a split task and a Skill gap chip for a task nobody can take', async () => {
      await render();

      const chips = Array.from(root.querySelectorAll('tbody tr')).map((row) =>
        row.querySelector('rm-status-chip')?.textContent.trim(),
      );
      expect(chips).toEqual([undefined, 'Split', 'Skill gap']);
      expect(root.querySelectorAll('tbody tr')[2].textContent).toContain(
        'No qualified person in the pool',
      );
    });
  });

  describe('opening details', () => {
    it('makes the task name the row button and asks for its details', async () => {
      await render();
      const requested: string[] = [];
      fixture.componentInstance.detailsRequested.subscribe((taskId) => requested.push(taskId));

      taskButton('T2').click();

      expect(requested).toEqual(['T2']);
      expect(taskButton('T2').getAttribute('aria-expanded')).toBe('false');
    });

    it('marks the open row and names the panel it controls', async () => {
      await render({ selectedTaskId: 'T2', panelId: 'panel-1' });

      expect(taskButton('T2').getAttribute('aria-expanded')).toBe('true');
      expect(taskButton('T2').getAttribute('aria-controls')).toBe('panel-1');
      expect(taskButton('T1').getAttribute('aria-controls')).toBeNull();
      expect(root.querySelectorAll('tbody tr')[1].classList).toContain('is-selected');
    });

    it('moves focus to a task button on request', async () => {
      await render();

      fixture.componentInstance.focusTask('T3');
      await fixture.whenStable();

      expect(document.activeElement).toBe(taskButton('T3'));
    });
  });

  describe('row actions', () => {
    it('names the task in each Edit button and More menu', async () => {
      await render();

      expect(editButton('T2').getAttribute('aria-label')).toBe(
        'Edit estimate for T2 Build the API',
      );
      expect(root.querySelector('[aria-label="More actions for T2 Build the API"]')).not.toBeNull();
    });

    it('asks to edit when Edit is pressed', async () => {
      await render();
      const started: string[] = [];
      fixture.componentInstance.editStarted.subscribe((taskId) => started.push(taskId));

      editButton('T1').click();

      expect(started).toEqual(['T1']);
    });

    it('makes Edit unavailable while the plan reloads', async () => {
      await render({ reloading: true });
      const started: string[] = [];
      fixture.componentInstance.editStarted.subscribe((taskId) => started.push(taskId));

      editButton('T1').click();

      expect(editButton('T1').getAttribute('aria-disabled')).toBe('true');
      expect(started).toEqual([]);
    });
  });

  describe('the More menu', () => {
    async function pick(taskId: string, itemLabel: string): Promise<void> {
      requireElement(root, `[aria-label="More actions for ${taskId}"]`, HTMLButtonElement).click();
      await fixture.whenStable();
      const item = Array.from(root.querySelectorAll<HTMLButtonElement>('[role="menuitem"]')).find(
        (candidate) => candidate.textContent.trim() === itemLabel,
      );
      if (item === undefined) {
        throw new Error(`No menu item "${itemLabel}".`);
      }
      item.click();
    }

    it('asks for the details of the task on Open details', async () => {
      await render();
      const requested: string[] = [];
      const started: string[] = [];
      fixture.componentInstance.detailsRequested.subscribe((taskId) => requested.push(taskId));
      fixture.componentInstance.editStarted.subscribe((taskId) => started.push(taskId));

      await pick('T1 Set up the database', 'Open details');

      expect(requested).toEqual(['T1']);
      expect(started).toEqual([]);
    });

    it('asks to edit the estimate of the task on Edit estimate', async () => {
      await render();
      const requested: string[] = [];
      const started: string[] = [];
      fixture.componentInstance.detailsRequested.subscribe((taskId) => requested.push(taskId));
      fixture.componentInstance.editStarted.subscribe((taskId) => started.push(taskId));

      await pick('T3 Design the dashboard', 'Edit estimate');

      expect(started).toEqual(['T3']);
      expect(requested).toEqual([]);
    });
  });

  describe('editing hours', () => {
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

    it('names the Save button by its busy text while saving (WCAG 2.5.3)', async () => {
      await render({ editingTaskId: 'T2', saving: true });

      const save = Array.from(root.querySelectorAll('button')).find(
        (candidate) => candidate.textContent.trim() === 'Saving…',
      );
      expect(save).toBeDefined();
      expect(save?.hasAttribute('aria-label')).toBe(false);
    });

    it('returns focus to the task button when the Edit button is not shown', async () => {
      await render({ editingTaskId: 'T2' });
      fixture.componentRef.setInput('editingTaskId', null);
      await fixture.whenStable();
      requireElement(root, 'tbody tr:nth-child(2) .actions-cell', HTMLElement).style.display =
        'none';

      fixture.componentInstance.focusEditButton('T2');
      await fixture.whenStable();

      expect(document.activeElement).toBe(taskButton('T2'));
    });

    it('finds a task whose id has characters that are special in a selector', async () => {
      const [first] = planVersion().tasks;
      await render({ tasks: [{ ...first, taskId: 'T.1"x' }] });

      fixture.componentInstance.focusTask('T.1"x');
      await fixture.whenStable();

      expect(document.activeElement).toBe(requireElement(root, '[data-task]', HTMLButtonElement));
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
  });

  describe('without tasks', () => {
    it('says so and offers the next step', async () => {
      await render({ tasks: [] });

      expect(root.textContent).toContain('This plan has no tasks.');
      expect(root.textContent).toContain('Use Start new run below.');
      expect(root.querySelector('table')).toBeNull();
    });
  });
});
