import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { requireElement } from '../../../../shared/ui/testing/dom.testing';
import { toTreeRows } from '../../data-access/plan-tree-rows';
import { type EstimateChangeRequest } from '../../models/plan.model';
import { planVersion } from '../../testing/planning.testing';
import { PlanTreeComponent } from './plan-tree.component';

interface Inputs {
  open?: readonly string[];
  contextKeys?: readonly string[];
  editingTaskId?: string | null;
  saving?: boolean;
  fieldError?: string | null;
  selectedKey?: string | null;
}

describe('PlanTreeComponent', () => {
  let fixture: ComponentFixture<PlanTreeComponent>;
  let root: HTMLElement;
  let toggled: string[];
  let opened: string[];
  let edits: string[];
  let saved: EstimateChangeRequest[];
  let cancels: number;

  async function render(inputs: Inputs = {}): Promise<void> {
    const plan = planVersion();
    const open = inputs.open ?? ['E1', 'S1.1', 'S1.2'];
    const contextKeys = inputs.contextKeys ?? [];
    fixture = TestBed.createComponent(PlanTreeComponent);
    fixture.componentRef.setInput(
      'rows',
      toTreeRows(plan.epics, plan.tasks, (key) => open.includes(key)).map((row) => ({
        ...row,
        isContext: contextKeys.includes(row.key),
      })),
    );
    fixture.componentRef.setInput('maxTaskHours', 80);
    for (const [name, value] of Object.entries({
      ...inputs,
      open: undefined,
      contextKeys: undefined,
    })) {
      if (value !== undefined) {
        fixture.componentRef.setInput(name, value);
      }
    }
    toggled = [];
    opened = [];
    edits = [];
    saved = [];
    cancels = 0;
    fixture.componentInstance.toggled.subscribe((key) => toggled.push(key));
    fixture.componentInstance.detailsRequested.subscribe((key) => opened.push(key));
    fixture.componentInstance.editStarted.subscribe((key) => edits.push(key));
    fixture.componentInstance.editCancelled.subscribe(() => cancels++);
    fixture.componentInstance.estimateSaved.subscribe((change) => saved.push(change));
    root = fixture.nativeElement as HTMLElement;
    document.body.append(root);
    await fixture.whenStable();
  }

  afterEach(() => {
    document.body.replaceChildren();
  });

  function row(key: string): HTMLElement {
    return requireElement(root, `tr[data-row="${key}"]`, HTMLElement);
  }

  function inRow<T extends HTMLElement>(key: string, selector: string, type: new () => T): T {
    return requireElement(row(key), selector, type);
  }

  function active(): HTMLElement {
    if (!(document.activeElement instanceof HTMLElement)) {
      throw new Error('Nothing has focus.');
    }
    return document.activeElement;
  }

  function press(target: HTMLElement, key: string, init: KeyboardEventInit = {}): void {
    target.dispatchEvent(new KeyboardEvent('keydown', { key, bubbles: true, ...init }));
  }

  describe('the grid', () => {
    it('is a labelled tree grid with a row per visible node and its level, size and position', async () => {
      await render();

      const grid = requireElement(root, '[role="treegrid"]', HTMLElement);
      expect(grid.getAttribute('aria-label')).toBe('Plan breakdown');
      expect(
        Array.from(root.querySelectorAll('tbody tr')).map((tr) => tr.getAttribute('data-row')),
      ).toEqual(['E1', 'S1.1', 'T1', 'S1.2', 'T2', 'E2']);
      expect(row('E1').getAttribute('aria-level')).toBe('1');
      expect(row('T2').getAttribute('aria-level')).toBe('3');
      expect(row('S1.2').getAttribute('aria-posinset')).toBe('2');
      expect(row('S1.2').getAttribute('aria-setsize')).toBe('2');
    });

    it('marks open and closed rows with aria-expanded and leaves tasks without it', async () => {
      await render({ open: ['E1'] });

      expect(row('E1').getAttribute('aria-expanded')).toBe('true');
      expect(row('S1.1').getAttribute('aria-expanded')).toBe('false');
      expect(row('E2').getAttribute('aria-expanded')).toBe('false');
      await render();
      expect(row('T1').hasAttribute('aria-expanded')).toBe(false);
    });

    it('has one tab stop: the first row, until another row takes focus', async () => {
      await render();

      expect(root.querySelectorAll('tr[tabindex="0"]')).toHaveLength(1);
      expect(row('E1').tabIndex).toBe(0);
      row('T2').dispatchEvent(new FocusEvent('focusin', { bubbles: true }));
      await fixture.whenStable();

      expect(row('T2').tabIndex).toBe(0);
      expect(row('E1').tabIndex).toBe(-1);
    });

    it('keeps its buttons out of the tab order', async () => {
      await render();

      expect(
        Array.from(root.querySelectorAll('tbody button')).every(
          (button) => button.getAttribute('tabindex') === '-1',
        ),
      ).toBe(true);
    });

    it('says in hidden text that a context row is only shown for its tasks', async () => {
      await render({ contextKeys: ['E1'] });

      expect(row('E1').textContent).toContain('(context)');
      expect(row('E1').classList).toContain('is-context');
      expect(row('E2').textContent).not.toContain('(context)');
    });

    it('shows a gap chip on a story with an unassigned task', async () => {
      await render();

      expect(inRow('E2', 'rm-status-chip', HTMLElement).textContent).toContain('skill gap');
    });
  });

  describe('with the mouse', () => {
    it('toggles a row from its chevron without opening the details', async () => {
      await render();

      inRow('E1', 'button.chevron', HTMLButtonElement).click();

      expect(toggled).toEqual(['E1']);
      expect(opened).toEqual([]);
    });

    it('opens the details of a row from its name', async () => {
      await render();

      inRow('T2', '[data-name="T2"]', HTMLButtonElement).click();

      expect(opened).toEqual(['T2']);
    });

    it('names the open panel on the selected row only', async () => {
      await render({ selectedKey: 'T2' });
      fixture.componentRef.setInput('panelId', 'panel');
      await fixture.whenStable();

      const selected = inRow('T2', '[data-name="T2"]', HTMLButtonElement);
      expect(selected.getAttribute('aria-expanded')).toBe('true');
      expect(selected.getAttribute('aria-controls')).toBe('panel');
      expect(row('T2').classList).toContain('is-selected');
      expect(inRow('T1', '[data-name="T1"]', HTMLButtonElement).hasAttribute('aria-controls')).toBe(
        false,
      );
    });
  });

  describe('with the keyboard', () => {
    it('moves between rows with the arrow keys and focuses them', async () => {
      await render();
      row('E1').focus();

      press(row('E1'), 'ArrowDown');
      await fixture.whenStable();

      expect(document.activeElement).toBe(row('S1.1'));
    });

    it('opens the details with Enter and starts the edit of a task with F2', async () => {
      await render();

      press(row('T1'), 'Enter');
      press(row('T1'), 'F2');
      press(row('E1'), 'F2');

      expect(opened).toEqual(['T1']);
      expect(edits).toEqual(['T1']);
    });

    it('collapses an open row with Left', async () => {
      await render();

      press(row('E1'), 'ArrowLeft');

      expect(toggled).toEqual(['E1']);
    });

    it('enters the cells of a task with Right, steps through them and leaves with Escape', async () => {
      await render();
      row('T1').focus();

      press(row('T1'), 'ArrowRight');
      expect(document.activeElement).toBe(inRow('T1', '[data-name="T1"]', HTMLButtonElement));

      press(active(), 'ArrowRight');
      expect(document.activeElement).toBe(inRow('T1', '[data-edit="T1"]', HTMLButtonElement));

      press(active(), 'Escape');
      expect(document.activeElement).toBe(row('T1'));
    });

    it('does not start another edit while an estimate is saving', async () => {
      await render({ saving: true });

      press(row('T1'), 'F2');

      expect(edits).toEqual([]);
    });
  });

  describe('the actions', () => {
    it('starts the edit from the pencil', async () => {
      await render();

      inRow('T2', '[data-edit="T2"]', HTMLButtonElement).click();

      expect(edits).toEqual(['T2']);
    });

    it('has no pencil on an epic or a story', async () => {
      await render();

      expect(row('E1').querySelector('[data-edit]')).toBeNull();
      expect(row('S1.1').querySelector('[data-edit]')).toBeNull();
    });

    it('offers Open details, Edit estimate and Pin to a person in the menu of a task', async () => {
      await render();

      inRow('T1', 'rm-overflow-menu button', HTMLButtonElement).click();
      await fixture.whenStable();

      const items = Array.from(root.querySelectorAll('[role="menuitem"]')).map((item) =>
        item.textContent.trim(),
      );
      expect(items).toEqual(['Open details', 'Edit estimate', 'Pin to a person…']);
    });

    it('makes the pencil unavailable while an estimate is saving', async () => {
      await render({ saving: true });

      expect(inRow('T1', '[data-edit="T1"]', HTMLButtonElement).disabled).toBe(true);
    });
  });

  describe('the hours editor', () => {
    function field(): HTMLInputElement {
      return requireElement(root, '#hours-field', HTMLInputElement);
    }

    function type(value: string): void {
      field().value = value;
      field().dispatchEvent(new Event('input'));
    }

    it('replaces the hours of the task being edited with a field holding its estimate', async () => {
      await render({ editingTaskId: 'T2' });

      expect(field().value).toBe('20');
      expect(inRow('T2', '#hours-field', HTMLInputElement)).toBe(field());
      expect(root.querySelectorAll('#hours-field')).toHaveLength(1);
    });

    it('emits the new hours on Save', async () => {
      await render({ editingTaskId: 'T2' });

      type('24');
      requireElement(root, '[aria-label="Save estimate for T2"]', HTMLButtonElement).click();

      expect(saved).toEqual([{ taskId: 'T2', estimatedHours: 24 }]);
    });

    it('cancels with the Cancel button and puts focus back on the Edit button', async () => {
      await render({ editingTaskId: 'T2' });

      requireElement(root, '[aria-label="Cancel editing T2"]', HTMLButtonElement).click();
      await fixture.whenStable();

      expect(cancels).toBe(1);
      expect(document.activeElement).toBe(inRow('T2', '[data-edit="T2"]', HTMLButtonElement));
    });

    it('shows the API message under the field', async () => {
      await render({ editingTaskId: 'T2', fieldError: 'Hours must be above 0 and at most 80.' });

      expect(requireElement(root, '#hours-error', HTMLElement).textContent).toContain(
        'Hours must be above 0 and at most 80.',
      );
    });

    it('moves focus to the hours field on request', async () => {
      await render({ editingTaskId: 'T2' });
      active().blur();

      fixture.componentInstance.focusHoursField();
      await fixture.whenStable();

      expect(document.activeElement).toBe(field());
    });

    it('leaves the keys typed in the field to the field', async () => {
      await render({ editingTaskId: 'T2' });

      press(field(), 'ArrowDown');
      press(field(), 'F2');

      expect(edits).toEqual([]);
    });
  });
});
