import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { type WhatIfEntry } from '../../data-access/what-if.store';
import { type WhatIfError } from '../../data-access/what-if-errors';
import { MEMBER_BEN, VERSION_ID } from '../../testing/plan-hierarchy.testing';
import { OLDER_VERSION_ID } from '../../testing/plan-version.testing';
import { preview, previewWithQuestion } from '../../testing/what-if.testing';
import { type CompareChoice } from '../plan-versions-dialog/plan-versions-dialog.component';
import { WhatIfDialogComponent, type WhatIfPersonChoice } from './what-if-dialog.component';

function failure(overrides: Partial<WhatIfError> = {}): WhatIfError {
  return {
    field: false,
    stale: false,
    message: 'The AI model did not answer. Try again.',
    action: 'retry',
    rejected: [],
    ...overrides,
  };
}

describe('WhatIfDialogComponent', () => {
  let fixture: ComponentFixture<WhatIfDialogComponent>;
  let root: HTMLElement;
  let sent: string[];
  let chosen: WhatIfPersonChoice[];
  let compared: CompareChoice[];
  let counts: { apply: number; discard: number; retry: number; reload: number };

  async function render(
    entries: readonly WhatIfEntry[] = [],
    inputs: Record<string, unknown> = {},
  ): Promise<void> {
    fixture = TestBed.createComponent(WhatIfDialogComponent);
    fixture.componentRef.setInput('open', true);
    fixture.componentRef.setInput('entries', entries);
    for (const [name, value] of Object.entries(inputs)) {
      fixture.componentRef.setInput(name, value);
    }
    sent = [];
    chosen = [];
    compared = [];
    counts = { apply: 0, discard: 0, retry: 0, reload: 0 };
    const dialog = fixture.componentInstance;
    dialog.sent.subscribe((message) => sent.push(message));
    dialog.personChosen.subscribe((choice) => chosen.push(choice));
    dialog.compareRequested.subscribe((choice) => compared.push(choice));
    dialog.applyRequested.subscribe(() => counts.apply++);
    dialog.discardRequested.subscribe(() => counts.discard++);
    dialog.retryRequested.subscribe(() => counts.retry++);
    dialog.reloadRequested.subscribe(() => counts.reload++);
    root = fixture.nativeElement as HTMLElement;
    document.body.append(root);
    await fixture.whenStable();
  }

  afterEach(() => {
    document.body.replaceChildren();
  });

  function button(label: string): HTMLButtonElement | undefined {
    return Array.from(root.querySelectorAll('button')).find(
      (candidate) => candidate.textContent.trim() === label,
    );
  }

  function textarea(): HTMLTextAreaElement {
    const found = root.querySelector('textarea');
    if (found === null) {
      throw new Error('The message box is missing.');
    }
    return found;
  }

  async function type(message: string): Promise<void> {
    const box = textarea();
    box.value = message;
    box.dispatchEvent(new Event('input'));
    await fixture.whenStable();
  }

  it('names the dialog and the conversation for assistive technology', async () => {
    await render();

    expect(root.querySelector('h2')?.textContent).toContain('Rebalance the plan');
    expect(root.querySelector('ol[role="log"]')?.getAttribute('aria-label')).toBe(
      'Rebalance conversation',
    );
  });

  it('shows the empty state before anything was written', async () => {
    await render();

    expect(root.textContent).toContain('No changes yet. Describe one below.');
  });

  it('sends what was written and clears the box', async () => {
    await render();
    await type('Asha is on leave for two weeks');

    button('Send')?.click();
    await fixture.whenStable();

    expect(sent).toEqual(['Asha is on leave for two weeks']);
    expect(textarea().value).toBe('');
  });

  it.each([
    ['empty', '   '],
    ['too long', 'x'.repeat(501)],
  ])('keeps a message that is %s so it can be corrected', async (_name, message) => {
    await render();
    await type(message);

    button('Send')?.click();
    await fixture.whenStable();

    expect(sent).toEqual([message]);
    expect(textarea().value).toBe(message);
  });

  it('keeps the message and shows the problem under the box when it was rejected', async () => {
    await render([], { fieldError: 'Write a change, up to 500 characters.' });

    expect(root.textContent).toContain('Write a change, up to 500 characters.');
    expect(textarea().getAttribute('aria-invalid')).toBe('true');
  });

  it('shows a reading row and a busy Send button while a message is read', async () => {
    await render([], { state: 'sending' });

    expect(root.querySelector('.reading')?.textContent).toContain('Reading your message…');
    expect(button('Reading…')?.getAttribute('aria-disabled')).toBe('true');
    expect(root.textContent).not.toContain('No changes yet');
  });

  it('shows what the user wrote and the preview, and lets the user apply or discard it', async () => {
    await render([
      { id: 1, kind: 'user', text: 'Asha is on leave' },
      { id: 2, kind: 'preview', preview: preview(), state: 'open', appliedNumber: null },
    ]);

    expect(root.textContent).toContain('Asha is on leave');
    expect(root.textContent).toContain('Leave: Asha Rao, 80 h');

    button('Apply as version 4')?.click();
    button('Discard')?.click();

    expect(counts).toEqual({ apply: 1, discard: 1, retry: 0, reload: 0 });
  });

  it('gives buttons only to the newest open preview', async () => {
    await render([
      { id: 1, kind: 'preview', preview: preview(), state: 'replaced', appliedNumber: null },
      { id: 2, kind: 'preview', preview: preview(), state: 'open', appliedNumber: null },
    ]);

    expect(root.textContent).toContain('Replaced by a newer preview');
    expect(root.querySelectorAll('button[type="button"]:not([aria-label])').length).toBe(2);
  });

  it('asks which person is meant and reports the choice with the change it belongs to', async () => {
    await render([
      {
        id: 1,
        kind: 'preview',
        preview: previewWithQuestion(),
        state: 'open',
        appliedNumber: null,
      },
    ]);

    expect(root.textContent).toContain('Which Ben do you mean?');
    expect(button('Apply as version 4')).toBeUndefined();

    root.querySelector<HTMLButtonElement>('[data-what-if-first-option]')?.click();

    expect(chosen).toEqual([{ changeIndex: 0, memberId: MEMBER_BEN }]);
  });

  it('confirms an applied version and offers to compare it with the one before', async () => {
    await render([
      {
        id: 1,
        kind: 'applied',
        versionId: VERSION_ID,
        number: 4,
        previousVersionId: OLDER_VERSION_ID,
        previousNumber: 3,
      },
    ]);

    expect(root.textContent).toContain(
      'Saved as version 4. Explanations for it can be asked for on the plan.',
    );

    button('Compare with version 3')?.click();

    expect(compared).toEqual([{ fromId: OLDER_VERSION_ID, toId: VERSION_ID }]);
  });

  it('offers Try again after a failure that can be repeated', async () => {
    await render([{ id: 1, kind: 'error', error: failure() }]);

    expect(root.textContent).toContain('The AI model did not answer. Try again.');

    button('Try again')?.click();

    expect(counts.retry).toBe(1);
  });

  it('offers Reload plan when the plan moved on', async () => {
    await render([
      {
        id: 1,
        kind: 'error',
        error: failure({ action: 'reload', stale: true, message: 'The plan changed.' }),
      },
    ]);

    button('Reload plan')?.click();

    expect(counts.reload).toBe(1);
    expect(button('Try again')).toBeUndefined();
  });

  it('lists why each rejected change could not be applied', async () => {
    await render([
      {
        id: 1,
        kind: 'error',
        error: failure({
          action: 'none',
          message: 'Nothing was changed.',
          rejected: ['Asha Rao is not on this plan.'],
        }),
      },
    ]);

    expect(root.textContent).toContain('Some changes can no longer be made:');
    expect(root.textContent).toContain('Asha Rao is not on this plan.');
    expect(button('Try again')).toBeUndefined();
  });

  it('closes on Escape unless a version is being saved', async () => {
    await render();
    let closed = 0;
    fixture.componentInstance.closed.subscribe(() => closed++);
    const dialog = root.querySelector('dialog');

    dialog?.dispatchEvent(new Event('cancel', { cancelable: true }));
    expect(closed).toBe(1);

    fixture.componentRef.setInput('state', 'applying');
    await fixture.whenStable();
    dialog?.dispatchEvent(new Event('cancel', { cancelable: true }));
    expect(closed).toBe(1);
  });
});
