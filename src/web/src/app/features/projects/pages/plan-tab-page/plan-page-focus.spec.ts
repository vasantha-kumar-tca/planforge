import { TestBed } from '@angular/core/testing';
import { DocumentAnnouncer } from '../../data-access/document-announcer.store';
import { PlanSelectionStore } from '../../data-access/plan-selection.store';
import { PlanTreeStore } from '../../data-access/plan-tree.store';
import { PlanStore } from '../../data-access/plan.store';
import { PlanPageFocus, type PlanFocusTargets } from './plan-page-focus';

const TASK = { storyId: 'S1', epicId: 'E1' };

describe('PlanPageFocus', () => {
  let focus: PlanPageFocus;
  let announcer: DocumentAnnouncer;
  let shownKeys: string[];
  let focused: string[];

  function provideShownRows(keys: string[]): void {
    shownKeys = keys;
  }

  beforeEach(() => {
    focused = [];
    shownKeys = [];
    TestBed.configureTestingModule({
      providers: [
        PlanPageFocus,
        DocumentAnnouncer,
        { provide: PlanStore, useValue: { loadStatus: () => 'loaded' } },
        { provide: PlanTreeStore, useValue: { rows: () => shownKeys.map((key) => ({ key })) } },
        { provide: PlanSelectionStore, useValue: { taskRow: () => TASK } },
      ],
    });
    focus = TestBed.inject(PlanPageFocus);
    announcer = TestBed.inject(DocumentAnnouncer);
    const targets: PlanFocusTargets = {
      tree: () => ({
        focusRow: (key) => focused.push(`row ${key}`),
        focusEditButton: (taskId) => focused.push(`edit ${taskId}`),
        focusMoreButton: (taskId) => focused.push(`more ${taskId}`),
      }),
      errorState: () => undefined,
      commentary: () => ({ focusDisclosure: () => focused.push('commentary') }),
      alertLink: () => undefined,
      pinControl: () => ({ focusPinButton: () => focused.push('pin button') }),
      heading: () => undefined,
      host: () => document.body,
    };
    focus.attach(targets);
  });

  describe('after a pin', () => {
    it('returns to the More menu of the row it was started from', () => {
      provideShownRows(['E1', 'S1', 'T1']);

      focus.afterPin('T1', 'row');

      expect(focused).toEqual(['more T1']);
    });

    it('returns to the pin button of the panel it was started from', () => {
      provideShownRows(['E1', 'S1', 'T1']);

      focus.afterPin('T1', 'panel');
      TestBed.tick();

      expect(focused).toEqual(['pin button']);
    });

    it.each(['row', 'panel'] as const)(
      'goes to the story, and says why, when the filters no longer show a task pinned from the %s',
      (origin) => {
        provideShownRows(['E1', 'S1']);

        focus.afterPin('T1', origin);
        TestBed.tick();

        expect(focused).toEqual(['row S1']);
        expect(announcer.message()).toContain('T1 no longer matches the filters.');
      },
    );

    it('goes to the epic when the story is hidden too, and to the first row when the epic is', () => {
      provideShownRows(['E1', 'T9']);
      focus.afterPin('T1', 'panel');
      provideShownRows(['E2', 'T9']);
      focus.afterPin('T1', 'panel');
      TestBed.tick();

      expect(focused).toEqual(['row E1', 'row E2']);
    });
  });

  it('returns to the Edit button after an estimate while the task is shown', () => {
    provideShownRows(['T1']);

    focus.afterEstimateSaved('T1');

    expect(focused).toEqual(['edit T1']);
  });

  it('moves focus to the commentary disclosure', () => {
    focus.commentary();

    expect(focused).toEqual(['commentary']);
  });
});
