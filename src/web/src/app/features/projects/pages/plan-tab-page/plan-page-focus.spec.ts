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
  let shownSet: ReadonlySet<string>;
  let focused: string[];

  function provideShownRows(keys: string[]): void {
    shownKeys = keys;
  }

  beforeEach(() => {
    focused = [];
    shownKeys = [];
    shownSet = new Set();
    TestBed.configureTestingModule({
      providers: [
        PlanPageFocus,
        DocumentAnnouncer,
        { provide: PlanStore, useValue: { loadStatus: () => 'loaded' } },
        {
          provide: PlanTreeStore,
          useValue: {
            rows: () => shownKeys.map((key) => ({ key })),
            shownKeys: () => shownSet,
            storiesById: () => new Map([['S1', { epic: { epicId: 'E1' } }]]),
          },
        },
        {
          provide: PlanSelectionStore,
          useValue: { taskRow: (key: string) => (key === 'T1' ? TASK : undefined) },
        },
      ],
    });
    focus = TestBed.inject(PlanPageFocus);
    announcer = TestBed.inject(DocumentAnnouncer);
    const targets: PlanFocusTargets = {
      tree: () => ({
        focusRow: (key) => focused.push(`row ${key}`),
        focusMoreButton: (taskId) => focused.push(`more ${taskId}`),
      }),
      errorState: () => undefined,
      commentary: () => ({ focusDisclosure: () => focused.push('commentary') }),
      risks: () => ({ focusDisclosure: () => focused.push('risks') }),
      alertLink: () => undefined,
      nodeDialog: () => ({
        focusPinButton: () => focused.push('pin button'),
        focusEditButton: () => focused.push('edit button'),
        focusHoursField: () => focused.push('hours field'),
      }),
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

    it('returns to the pin button of the dialog it was started from', () => {
      provideShownRows(['E1', 'S1', 'T1']);

      focus.afterPin('T1', 'dialog');
      TestBed.tick();

      expect(focused).toEqual(['pin button']);
    });

    it('goes to the story, and says why, when the filters no longer show a task pinned from its row', () => {
      provideShownRows(['E1', 'S1']);

      focus.afterPin('T1', 'row');
      TestBed.tick();

      expect(focused).toEqual(['row S1']);
      expect(announcer.message()).toContain('T1 no longer matches the filters.');
    });

    it('goes to the epic when the story is hidden too, and to the first row when the epic is', () => {
      provideShownRows(['E1', 'T9']);
      focus.afterPin('T1', 'row');
      provideShownRows(['E2', 'T9']);
      focus.afterPin('T1', 'row');
      TestBed.tick();

      expect(focused).toEqual(['row E1', 'row E2']);
    });
  });

  it('returns to Edit estimate in the dialog after an estimate', () => {
    focus.afterEstimateSaved();

    expect(focused).toEqual(['edit button']);
  });

  it('moves to the hours field when the estimate was refused', () => {
    focus.toHoursField();

    expect(focused).toEqual(['hours field']);
  });

  describe('after the node dialog closes', () => {
    it('focuses the row it showed while the tree still has it', () => {
      shownKeys = ['T1'];
      shownSet = new Set(['T1']);

      focus.afterNodeDialogClosed('T1');
      TestBed.tick();

      expect(focused).toEqual(['row T1']);
    });

    it('goes to the story, and says why, when the filters hide the row', () => {
      provideShownRows(['E1', 'S1']);

      focus.afterNodeDialogClosed('T1');
      TestBed.tick();

      expect(focused).toEqual(['row S1']);
      expect(announcer.message()).toContain('T1 no longer matches the filters.');
    });

    it('goes to the epic of a story that is gone, and to the first row when the epic is gone too', () => {
      provideShownRows(['E1', 'T9']);
      focus.afterNodeDialogClosed('S1');
      TestBed.tick();
      provideShownRows(['E2', 'T9']);
      focus.afterNodeDialogClosed('S1');
      TestBed.tick();

      expect(focused).toEqual(['row E1', 'row E2']);
    });
  });

  it('moves focus to the commentary disclosure', () => {
    focus.commentary();

    expect(focused).toEqual(['commentary']);
  });

  it('moves focus to the gaps and risks disclosure once the retry has started', () => {
    focus.beforeRisksRetry();
    TestBed.tick();

    expect(focused).toEqual(['risks']);
  });

  it('moves focus to the row of a person a finding named', () => {
    const row = document.createElement('th');
    row.id = 'member-4444';
    row.tabIndex = -1;
    document.body.append(row);

    focus.toMember('4444');

    expect(document.activeElement).toBe(row);
    row.remove();
  });

  it('does nothing for a person the table does not show', () => {
    expect(() => {
      focus.toMember('missing');
    }).not.toThrow();
  });
});
