import { Location } from '@angular/common';
import { provideLocationMocks, type SpyLocation } from '@angular/common/testing';
import { ApplicationRef, computed, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { PlanSelectionStore } from '../../data-access/plan-selection.store';
import { PlanTreeStore } from '../../data-access/plan-tree.store';
import { PlanStore } from '../../data-access/plan.store';
import { PlanNodeDialogFlow } from './plan-node-dialog-flow';
import { PlanPageFocus } from './plan-page-focus';

/**
 * The flow is tested with the real router on a mocked Location, so Back, replace and push are the
 * router's own. The stores are small stand-ins: what matters here is only which keys the plan has.
 */
describe('PlanNodeDialogFlow', () => {
  const knownKeys = signal<ReadonlySet<string>>(new Set(['T1', 'T2']));
  const openKey = signal<string | null>(null);
  const revealed: string[] = [];
  const closedRows: string[] = [];
  let flow: PlanNodeDialogFlow;
  let router: Router;
  let location: SpyLocation;
  let app: ApplicationRef;

  beforeEach(async () => {
    knownKeys.set(new Set(['T1', 'T2']));
    openKey.set(null);
    revealed.length = 0;
    closedRows.length = 0;
    TestBed.configureTestingModule({
      providers: [
        PlanNodeDialogFlow,
        provideRouter([]),
        provideLocationMocks(),
        {
          provide: PlanStore,
          useValue: {
            loadStatus: signal('loaded'),
            plan: signal({ number: 1 }),
            editingTaskId: signal<string | null>(null),
            startEdit: () => undefined,
            cancelEdit: () => undefined,
          },
        },
        {
          provide: PlanSelectionStore,
          useValue: {
            selectedKey: openKey.asReadonly(),
            selection: computed(() => {
              const key = openKey();
              return key !== null && knownKeys().has(key) ? { kind: 'task', key } : null;
            }),
            open: (key: string) => {
              openKey.set(key);
            },
            close: () => {
              openKey.set(null);
            },
          },
        },
        {
          provide: PlanTreeStore,
          useValue: {
            reveal: (key: string) => {
              revealed.push(key);
            },
          },
        },
        {
          provide: PlanPageFocus,
          useValue: {
            whenRendered: (callback: () => void) => {
              callback();
            },
            afterNodeDialogClosed: (key: string) => {
              closedRows.push(key);
            },
          },
        },
      ],
    });
    router = TestBed.inject(Router);
    location = TestBed.inject(Location) as SpyLocation;
    app = TestBed.inject(ApplicationRef);
    router.setUpLocationChangeListener();
    flow = TestBed.inject(PlanNodeDialogFlow);
    flow.watchAddress();
    await router.navigateByUrl('/');
    await settle();
  });

  /** Lets the router answer and the effects react, a few rounds because one answer starts the next. */
  async function settle(): Promise<void> {
    for (let round = 0; round < 3; round++) {
      await app.whenStable();
      TestBed.tick();
    }
  }

  /** The mocked Location answers at once, but the router handles a pop on a timer of its own. */
  async function routerHandlesPop(): Promise<void> {
    await new Promise<void>((resolve) => {
      setTimeout(resolve);
    });
    await settle();
  }

  async function goBack(): Promise<void> {
    location.back();
    await routerHandlesPop();
  }

  it.each(['', '  '])(
    'ignores an empty id %j: no edit, no dialog, no address change',
    async (id) => {
      const startEdit = vi.spyOn(TestBed.inject(PlanStore), 'startEdit');

      flow.openForEdit(id);
      flow.open(id);
      flow.moveTo(id);
      await settle();

      expect(startEdit).not.toHaveBeenCalled();
      expect(flow.isOpen()).toBe(false);
      expect(router.url).toBe('/');
    },
  );

  it('opens a row with a new history entry, so Back closes the dialog', async () => {
    flow.open('T1');
    await settle();
    expect(flow.isOpen()).toBe(true);
    expect(router.url).toBe('/?item=T1');

    await goBack();

    expect(flow.item()).toBeNull();
    expect(flow.isOpen()).toBe(false);
    expect(closedRows).toEqual(['T1']);
  });

  it('opens a task from Charts in Breakdown in one step, and Back returns to Charts', async () => {
    await router.navigateByUrl('/?view=charts');
    await settle();

    flow.openInBreakdown('T1', null);
    await settle();

    expect(router.url).toBe('/?item=T1');
    expect(flow.isOpen()).toBe(true);
    await goBack();
    expect(router.url).toBe('/?view=charts');
  });

  it('ignores an empty id when opening in Breakdown', async () => {
    flow.openInBreakdown(' ', null);
    await settle();

    expect(router.url).toBe('/');
  });

  it('returns focus to the control a finding opened the dialog from, when it is still there', async () => {
    const opener = document.createElement('button');
    document.body.append(opener);
    const focused = vi.spyOn(opener, 'focus');

    flow.open('T1', opener);
    await settle();
    await goBack();

    expect(focused).toHaveBeenCalledOnce();
    expect(closedRows).toEqual([]);
    opener.remove();
  });

  it('falls back to the row when the opener is gone', async () => {
    const opener = document.createElement('button');

    flow.open('T1', opener);
    await settle();
    await goBack();

    expect(closedRows).toEqual(['T1']);
  });

  it('replaces the history entry when the dialog moves to another node, so one Back closes it', async () => {
    flow.open('T1');
    await settle();

    flow.moveTo('T2');
    await settle();
    expect(router.url).toBe('/?item=T2');
    expect(revealed).toContain('T2');

    await goBack();

    expect(flow.item()).toBeNull();
    expect(closedRows).toEqual(['T2']);
  });

  it('steps back on Close when the dialog was opened in this session', async () => {
    const back = vi.spyOn(location, 'back');
    flow.open('T1');
    await settle();

    flow.close();
    await routerHandlesPop();

    expect(back).toHaveBeenCalledOnce();
    expect(flow.item()).toBeNull();
  });

  it('replaces the address on Close after a deep link, instead of going back out of the app', async () => {
    const back = vi.spyOn(location, 'back');
    await router.navigateByUrl('/?item=T1');
    await settle();
    expect(flow.isOpen()).toBe(true);

    flow.close();
    await settle();

    expect(back).not.toHaveBeenCalled();
    expect(router.url).toBe('/');
    expect(flow.isOpen()).toBe(false);
  });

  it('drops an item the plan does not have from the address, with a notice', async () => {
    await router.navigateByUrl('/?item=T404');
    await settle();

    expect(router.url).toBe('/');
    expect(flow.notice()).toBe('T404');
    expect(flow.isOpen()).toBe(false);
  });

  it('drops the item on the Charts view without a notice, because no dialog belongs there', async () => {
    await router.navigateByUrl('/?view=charts&item=T404');
    await settle();

    expect(router.url).toBe('/?view=charts');
    expect(flow.notice()).toBeNull();
  });

  it('keeps the dialog open, saying the item is gone, when a new plan version no longer has it', async () => {
    flow.open('T1');
    await settle();

    knownKeys.set(new Set(['T2']));
    await settle();

    expect(flow.item()).toBe('T1');
    expect(flow.isOpen()).toBe(true);
    expect(flow.notice()).toBeNull();
    expect(router.url).toBe('/?item=T1');
  });

  it('forgets an earlier notice when a row is opened', async () => {
    await router.navigateByUrl('/?item=T404');
    await settle();

    flow.open('T1');
    await settle();

    expect(flow.notice()).toBeNull();
  });
});
