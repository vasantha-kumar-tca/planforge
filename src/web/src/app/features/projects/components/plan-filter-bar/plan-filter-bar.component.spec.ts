import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { requireElement } from '../../../../shared/ui/testing/dom.testing';
import {
  comboboxOf,
  openOptionList,
  optionLabels,
  pressKey,
  selectOption,
} from '../../../../shared/ui/testing/option-list.testing';
import { setViewport } from '../../../../shared/ui/testing/viewport.testing';
import { MEMBER_ANNA, MEMBER_BEN } from '../../testing/plan-hierarchy.testing';
import { type PlanFilterQuery } from '../../models/plan.model';
import { PlanFilterBarComponent, SEARCH_DEBOUNCE_MS } from './plan-filter-bar.component';

const OPTIONS = {
  people: [
    { memberId: MEMBER_ANNA, memberName: 'Anna Berg' },
    { memberId: MEMBER_BEN, memberName: 'Ben Cole' },
  ],
  layers: ['Backend', 'Frontend'],
};

describe('PlanFilterBarComponent', () => {
  let fixture: ComponentFixture<PlanFilterBarComponent>;
  let root: HTMLElement;
  let changes: PlanFilterQuery[];
  let events: string[];

  async function render(
    viewport: 'narrow' | 'desktop' | 'column',
    applied: PlanFilterQuery = {},
    isFiltered = false,
  ): Promise<void> {
    setViewport(viewport);
    fixture = TestBed.createComponent(PlanFilterBarComponent);
    fixture.componentRef.setInput('options', OPTIONS);
    fixture.componentRef.setInput('applied', applied);
    fixture.componentRef.setInput('isFiltered', isFiltered);
    changes = [];
    events = [];
    fixture.componentInstance.filtersChanged.subscribe((query) => changes.push(query));
    fixture.componentInstance.cleared.subscribe(() => events.push('cleared'));
    root = fixture.nativeElement as HTMLElement;
    document.body.append(root);
    await fixture.whenStable();
  }

  afterEach(() => {
    vi.useRealTimers();
    document.body.replaceChildren();
  });

  function field(label: string): HTMLElement {
    const control = requireElement(root, `[id$="-${label}"][role="combobox"]`, HTMLElement);
    const host = control.closest<HTMLElement>('rm-select-field');
    if (host === null) {
      throw new Error(`The ${label} control is not inside an rm-select-field.`);
    }
    return host;
  }

  function shown(label: string): string {
    return comboboxOf(field(label)).textContent.trim();
  }

  async function labelsOf(label: string): Promise<string[]> {
    await openOptionList(field(label));
    const labels = optionLabels(field(label));
    await pressKey(field(label), 'Escape');
    return labels;
  }

  async function pick(label: string, option: string): Promise<void> {
    await selectOption(field(label), option);
  }

  function search(): HTMLInputElement {
    return requireElement(root, 'input[id$="-search"]', HTMLInputElement);
  }

  function buttonLabelled(text: string): HTMLButtonElement | undefined {
    return Array.from(root.querySelectorAll('button')).find(
      (button) => button.textContent.replace(/\s+/g, ' ').trim() === text,
    );
  }

  describe('wide', () => {
    it('shows the search and the three selects with their placeholders and options', async () => {
      await render('column');

      expect(root.textContent).toContain('Task, story or epic name or key');
      expect(await labelsOf('assignee')).toEqual(['All people', 'Anna Berg', 'Ben Cole']);
      expect(await labelsOf('layer')).toEqual(['All layers', 'Backend', 'Frontend']);
      expect(await labelsOf('status')).toEqual(['Any status', 'Unassigned', 'Skill gap']);
    });

    it('reports a pick at once, combined with the other filters, and maps the status', async () => {
      await render('column');

      await pick('layer', 'Backend');
      await pick('status', 'Skill gap');

      expect(changes).toEqual([{ layer: 'Backend' }, { layer: 'Backend', status: 'SkillGap' }]);
    });

    it('shows the applied filters in the fields', async () => {
      await render('column', { assignee: MEMBER_BEN, status: 'Unassigned' }, true);

      expect(shown('assignee')).toBe('Ben Cole');
      expect(shown('status')).toBe('Unassigned');
    });

    it('shows Clear filters only while filtered, and reports it', async () => {
      await render('column');
      expect(buttonLabelled('Clear filters')).toBeUndefined();

      fixture.componentRef.setInput('isFiltered', true);
      await fixture.whenStable();
      buttonLabelled('Clear filters')?.click();

      expect(events).toEqual(['cleared']);
    });

    it('shows the applied filters again when the page hands over the same filters as a new object', async () => {
      await render('column');
      await pick('assignee', 'Ben Cole');
      await fixture.whenStable();
      expect(shown('assignee')).toBe('Ben Cole');

      fixture.componentRef.setInput('applied', {});
      await fixture.whenStable();

      expect(shown('assignee')).toBe('All people');
    });

    it('keeps the fields in a row from 1200px only', async () => {
      await render('desktop');

      expect(root.querySelector('.bar [role="combobox"]')).toBeNull();
      expect(buttonLabelled('Filters')).toBeDefined();
    });

    it.each(['narrow', 'desktop', 'column'] as const)(
      'renders no Expand all, Collapse all or More view actions at the %s width',
      async (viewport) => {
        await render(viewport);

        expect(buttonLabelled('Expand all')).toBeUndefined();
        expect(buttonLabelled('Collapse all')).toBeUndefined();
        expect(root.querySelector('button[aria-label="More view actions"]')).toBeNull();
        expect(root.querySelector('rm-overflow-menu')).toBeNull();
      },
    );
  });

  describe('search', () => {
    it('waits for the user to stop typing before it reports', async () => {
      await render('column');
      vi.useFakeTimers();

      search().value = 'api';
      search().dispatchEvent(new Event('input'));
      search().value = 'api gateway ';
      search().dispatchEvent(new Event('input'));
      vi.advanceTimersByTime(SEARCH_DEBOUNCE_MS - 1);
      expect(changes).toEqual([]);
      vi.advanceTimersByTime(1);

      expect(changes).toEqual([{ q: 'api gateway' }]);
    });

    it('does not report a pending search after Clear filters', async () => {
      await render('column', {}, true);
      vi.useFakeTimers();
      search().value = 'api';
      search().dispatchEvent(new Event('input'));

      buttonLabelled('Clear filters')?.click();
      vi.advanceTimersByTime(SEARCH_DEBOUNCE_MS);

      expect(changes).toEqual([]);
    });

    it('moves focus to the search on request', async () => {
      await render('column');

      fixture.componentInstance.focusSearch();

      expect(document.activeElement).toBe(search());
    });
  });

  describe('narrow', () => {
    it('keeps the search in the bar and the other filters behind a Filters button', async () => {
      await render('narrow');

      expect(search()).toBeTruthy();
      expect(root.querySelector('[role="combobox"]')).not.toBeNull();
      expect(buttonLabelled('Filters')).toBeDefined();
      expect(root.querySelector('dialog')?.hasAttribute('open')).toBe(false);
    });

    it('counts the filters in the dialog on the button', async () => {
      await render('narrow', { layer: 'Backend', status: 'SkillGap', q: 'api' }, true);

      expect(buttonLabelled('Filters (2)')).toBeDefined();
    });

    it('opens the dialog with the selects and closes it with Done', async () => {
      await render('narrow');

      buttonLabelled('Filters')?.click();
      await fixture.whenStable();
      expect(requireElement(root, 'dialog', HTMLDialogElement).hasAttribute('open')).toBe(true);
      expect(requireElement(root, 'dialog h2', HTMLElement).textContent).toBe('Filters');

      buttonLabelled('Done')?.click();
      await fixture.whenStable();

      expect(requireElement(root, 'dialog', HTMLDialogElement).hasAttribute('open')).toBe(false);
    });
  });
});
