import { ApplicationRef, ElementRef } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { PlanStore } from '../../data-access/plan.store';
import { PlanVersionsStore } from '../../data-access/plan-versions.store';
import { WhatIfStore } from '../../data-access/what-if.store';
import { PlanVersionsFlow } from './plan-versions-flow';
import { WhatIfFlow } from './what-if-flow';

const PROJECT_ID = 'project-1';

describe('WhatIfFlow', () => {
  let flow: WhatIfFlow;
  let app: ApplicationRef;
  let host: HTMLElement;
  let calls: string[];
  let applySaved: boolean;

  function addControl(tag: string, attribute: string): HTMLElement {
    const element = document.createElement(tag);
    element.setAttribute(attribute, '');
    host.append(element);
    return element;
  }

  beforeEach(() => {
    calls = [];
    applySaved = true;
    host = document.createElement('div');
    document.body.append(host);
    TestBed.configureTestingModule({
      providers: [
        WhatIfFlow,
        { provide: ElementRef, useValue: new ElementRef(host) },
        {
          provide: WhatIfStore,
          useValue: {
            enter: (id: string) => calls.push(`enter ${id}`),
            send: (message: string) => {
              calls.push(`send ${message}`);
              return Promise.resolve();
            },
            choose: (index: number, memberId: string) => {
              calls.push(`choose ${String(index)} ${memberId}`);
              return Promise.resolve();
            },
            apply: () => Promise.resolve(applySaved),
            discard: () => calls.push('discard'),
            retry: () => {
              calls.push('retry');
              return Promise.resolve();
            },
            dismissErrors: () => calls.push('dismissErrors'),
          },
        },
        {
          provide: PlanStore,
          useValue: {
            loadLatest: (id: string) => {
              calls.push(`loadLatest ${id}`);
              return Promise.resolve();
            },
          },
        },
        {
          provide: PlanVersionsStore,
          useValue: {
            loadList: (id: string) => {
              calls.push(`loadList ${id}`);
              return Promise.resolve();
            },
          },
        },
        {
          provide: PlanVersionsFlow,
          useValue: {
            compare: (id: string, choice: { fromId: string; toId: string }) =>
              calls.push(`compare ${id} ${choice.fromId} ${choice.toId}`),
          },
        },
      ],
    });
    flow = TestBed.inject(WhatIfFlow);
    app = TestBed.inject(ApplicationRef);
  });

  afterEach(() => {
    host.remove();
  });

  it('opens the chat of the project and puts focus in the message box', () => {
    const wrapper = addControl('div', 'data-what-if-input');
    const box = document.createElement('textarea');
    wrapper.append(box);

    flow.open(PROJECT_ID);
    app.tick();

    expect(flow.isOpen()).toBe(true);
    expect(calls).toEqual(['enter project-1']);
    expect(document.activeElement).toBe(box);
  });

  it('closes the chat', () => {
    flow.open(PROJECT_ID);

    flow.close();

    expect(flow.isOpen()).toBe(false);
  });

  it('moves focus to the first option when a message needs a choice', async () => {
    const option = addControl('button', 'data-what-if-first-option');

    await flow.send('Ben is on leave');
    app.tick();

    expect(calls).toEqual(['send Ben is on leave']);
    expect(document.activeElement).toBe(option);
  });

  it('checks the chosen person', async () => {
    await flow.choose(1, 'member-9');

    expect(calls).toEqual(['choose 1 member-9']);
  });

  it('moves focus to the newest Compare button after a version was saved', async () => {
    addControl('button', 'data-what-if-compare');
    const newest = addControl('button', 'data-what-if-compare');

    await flow.apply();
    app.tick();

    expect(document.activeElement).toBe(newest);
  });

  it('does not fail when a version was saved but no Compare button is shown', async () => {
    await flow.apply();

    expect(() => {
      app.tick();
    }).not.toThrow();
  });

  it('leaves focus alone when nothing was saved', async () => {
    applySaved = false;
    const compare = addControl('button', 'data-what-if-compare');

    await flow.apply();
    app.tick();

    expect(document.activeElement).not.toBe(compare);
  });

  it('returns focus to the message box after a discard', () => {
    const wrapper = addControl('div', 'data-what-if-input');
    const box = document.createElement('textarea');
    wrapper.append(box);

    flow.discard();
    app.tick();

    expect(calls).toEqual(['discard']);
    expect(document.activeElement).toBe(box);
  });

  it('repeats the failed step', async () => {
    await flow.retry();

    expect(calls).toEqual(['retry']);
  });

  it('opens the comparison through the versions flow', () => {
    flow.compare(PROJECT_ID, { fromId: 'v3', toId: 'v4' });

    expect(calls).toEqual(['compare project-1 v3 v4']);
  });

  it('reads the plan and the version list again, then drops the failure', async () => {
    await flow.reload(PROJECT_ID);

    expect(calls).toEqual(['loadLatest project-1', 'loadList project-1', 'dismissErrors']);
  });
});
