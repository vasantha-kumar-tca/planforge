import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { requireElement } from '../../../../shared/ui/testing/dom.testing';
import { toRejectedViews, toSuggestionViews } from '../../data-access/commentary-view';
import { planTask, readyCommentary } from '../../testing/planning.testing';
import { AllocationCommentaryComponent } from './allocation-commentary.component';

const TASKS = new Map([['T1', planTask()]]);

describe('AllocationCommentaryComponent', () => {
  async function render(
    inputs: Record<string, unknown>,
  ): Promise<ComponentFixture<AllocationCommentaryComponent>> {
    const fixture = TestBed.createComponent(AllocationCommentaryComponent);
    fixture.componentRef.setInput('viewState', 'ready');
    fixture.componentRef.setInput(
      'suggestions',
      toSuggestionViews(readyCommentary(), { tasks: TASKS, members: [] }),
    );
    fixture.componentRef.setInput('rejected', toRejectedViews(readyCommentary(), TASKS));
    for (const [name, value] of Object.entries(inputs)) {
      fixture.componentRef.setInput(name, value);
    }
    await fixture.whenStable();
    return fixture;
  }

  function root(fixture: ComponentFixture<unknown>): HTMLElement {
    return fixture.nativeElement as HTMLElement;
  }

  function button(fixture: ComponentFixture<unknown>, text: string): HTMLButtonElement {
    const found = Array.from(root(fixture).querySelectorAll('button')).find((candidate) =>
      candidate.textContent.includes(text),
    );
    if (found === undefined) {
      throw new Error(`No button "${text}".`);
    }
    return found;
  }

  afterEach(() => {
    document.body.replaceChildren();
  });

  it('shows the draft explanations while the matcher writes, as text only', async () => {
    const fixture = await render({
      viewState: 'loading',
      draftLines: ['T1 went to Ana', '<i>x</i>'],
    });

    expect(root(fixture).querySelector('rm-agent-draft .label')?.textContent).toBe('Draft');
    expect(root(fixture).querySelector('rm-agent-draft .text')?.textContent).toBe(
      'T1 went to Ana\n<i>x</i>',
    );
    expect(root(fixture).querySelector('i')).toBeNull();
    expect(root(fixture).querySelector('[aria-live]')).toBeNull();
  });

  it('shows no draft once the answer is here', async () => {
    const fixture = await render({ viewState: 'ready', draftLines: ['stale'] });

    expect(root(fixture).querySelector('rm-agent-draft')).toBeNull();
  });

  it('shows the running state while the matcher writes', async () => {
    const fixture = await render({ viewState: 'loading' });

    expect(root(fixture).textContent).toContain('Writing explanations and suggestions');
  });

  it('lists the suggestions with an Apply button that names its suggestion', async () => {
    const fixture = await render({});

    expect(root(fixture).textContent).toContain('Ben can take T1 so Anna has room for T2.');
    expect(button(fixture, 'Apply').getAttribute('aria-label')).toBe('Apply suggestion SG1');
  });

  it('asks to apply the suggestion', async () => {
    const fixture = await render({});
    const applied: string[] = [];
    fixture.componentInstance.applyRequested.subscribe((id) => applied.push(id));

    button(fixture, 'Apply').click();

    expect(applied).toEqual(['SG1']);
  });

  it('shows the error of the suggestion it belongs to', async () => {
    const fixture = await render({
      applyError: { suggestionId: 'SG1', message: 'Could not apply the suggestion. Try again.' },
    });

    expect(requireElement(root(fixture), '[role="alert"]', HTMLElement).textContent).toBe(
      'Could not apply the suggestion. Try again.',
    );
  });

  it('keeps the rejected suggestions collapsed until asked', async () => {
    const fixture = await render({});
    const changes: boolean[] = [];
    fixture.componentInstance.rejectedExpandedChange.subscribe((open) => changes.push(open));

    expect(requireElement(root(fixture), '.rejected ul', HTMLElement).hidden).toBe(true);
    button(fixture, 'Rejected suggestions (1)').click();

    expect(changes).toEqual([true]);
  });

  it('keeps the element each disclosure controls in the page while collapsed', async () => {
    const fixture = await render({ expanded: false, rejectedExpanded: false });

    for (const disclosure of Array.from(root(fixture).querySelectorAll('button[aria-controls]'))) {
      const controlled = root(fixture).querySelector(
        `#${disclosure.getAttribute('aria-controls') ?? ''}`,
      );
      expect(controlled).not.toBeNull();
      expect(controlled?.hasAttribute('hidden')).toBe(true);
    }
  });

  it('shows the refusal when the rejected list is open', async () => {
    const fixture = await render({ rejectedExpanded: true });

    expect(root(fixture).textContent).toContain('Not applied:');
  });

  it('says why there are no explanations, and offers no retry when no model is set up', async () => {
    const fixture = await render({ viewState: 'unavailable', unavailableReason: 'NotConfigured' });

    expect(root(fixture).textContent).toContain('No language model is configured');
    expect(root(fixture).textContent).not.toContain('Try again');
  });

  it('offers a retry when the request failed', async () => {
    const fixture = await render({ viewState: 'unavailable', unavailableReason: 'Failed' });
    let retried = 0;
    fixture.componentInstance.retryRequested.subscribe(() => retried++);

    button(fixture, 'Try again').click();

    expect(retried).toBe(1);
  });

  it('is one row that opens the sheet on a narrow screen', async () => {
    const fixture = await render({ layout: 'row' });
    let opened = 0;
    fixture.componentInstance.openRequested.subscribe(() => opened++);

    requireElement(root(fixture), 'button.row-button', HTMLButtonElement).click();

    expect(opened).toBe(1);
  });
});
