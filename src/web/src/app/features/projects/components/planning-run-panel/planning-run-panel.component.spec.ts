import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { clarifiedRun } from '../../testing/clarification.testing';
import { requireElement } from '../../../../shared/ui/testing/dom.testing';
import { type StreamState } from '../../data-access/planning-run.store';
import { type ExternalCall, type PlanningRun } from '../../models/planning.model';
import { externalCall, planningRun, planningWarning } from '../../testing/planning.testing';
import { PlanningRunPanelComponent } from './planning-run-panel.component';

interface Inputs {
  run: PlanningRun;
  streamState?: StreamState;
  error?: string | null;
  notResumable?: boolean;
  draftLines?: readonly string[];
  externalCalls?: readonly ExternalCall[];
}

describe('PlanningRunPanelComponent', () => {
  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideRouter([])] });
  });

  async function render(inputs: Inputs): Promise<ComponentFixture<PlanningRunPanelComponent>> {
    const fixture = TestBed.createComponent(PlanningRunPanelComponent);
    for (const [name, value] of Object.entries(inputs)) {
      fixture.componentRef.setInput(name, value);
    }
    await fixture.whenStable();
    return fixture;
  }

  function root(fixture: ComponentFixture<unknown>): HTMLElement {
    return fixture.nativeElement as HTMLElement;
  }

  function button(
    fixture: ComponentFixture<unknown>,
    label: string,
  ): HTMLButtonElement | undefined {
    return Array.from(root(fixture).querySelectorAll<HTMLButtonElement>('button')).find(
      (candidate) => candidate.textContent.includes(label),
    );
  }

  describe('external calls', () => {
    it('lists the calls inside the running step', async () => {
      const fixture = await render({
        run: planningRun({ stage: 'DesigningBlueprint' }),
        externalCalls: [externalCall({ status: 'Done' })],
      });

      const step = root(fixture).querySelectorAll('li')[2];
      expect(step.querySelector('rm-external-call-lines h4')?.textContent).toBe('External calls');
    });

    it('draws no list when the stage made no calls', async () => {
      const fixture = await render({ run: planningRun({ stage: 'DesigningBlueprint' }) });

      expect(root(fixture).querySelector('rm-external-call-lines ul')).toBeNull();
    });
  });

  describe('draft text', () => {
    it('shows the draft inside the running step, marked as a draft', async () => {
      const fixture = await render({
        run: planningRun({ stage: 'DecomposingTasks' }),
        draftLines: ['Set up CI', 'Write the API'],
      });

      const step = root(fixture).querySelectorAll('li')[1];
      expect(step.textContent).toContain('Breaking the work into tasks');
      expect(step.querySelector('rm-agent-draft .label')?.textContent).toBe('Draft');
      expect(step.querySelector('rm-agent-draft .text')?.textContent).toBe(
        'Set up CI\nWrite the API',
      );
    });

    it('shows it in the designing step too', async () => {
      const fixture = await render({
        run: planningRun({ stage: 'DesigningBlueprint' }),
        draftLines: ['Angular for the front end'],
      });

      expect(root(fixture).querySelectorAll('li')[2].textContent).toContain('Angular for the');
    });

    it('shows an HTML payload as text, not as markup', async () => {
      const fixture = await render({
        run: planningRun({ stage: 'DecomposingTasks' }),
        draftLines: ['<b>bold</b><img src=x>'],
      });

      expect(root(fixture).querySelector('rm-agent-draft b')).toBeNull();
      expect(root(fixture).querySelector('img')).toBeNull();
      expect(root(fixture).querySelector('rm-agent-draft .text')?.textContent).toBe(
        '<b>bold</b><img src=x>',
      );
    });

    it('keeps the draft out of every live region', async () => {
      const fixture = await render({
        run: planningRun({ stage: 'DecomposingTasks' }),
        draftLines: ['Set up CI'],
      });

      const draft = requireElement(root(fixture), 'rm-agent-draft', HTMLElement);
      expect(draft.closest('[aria-live], [role="status"], [role="alert"]')).toBeNull();
      expect(draft.querySelector('[aria-live]')).toBeNull();
    });

    it('shows no draft block without lines', async () => {
      const fixture = await render({ run: planningRun({ stage: 'DecomposingTasks' }) });

      expect(root(fixture).querySelector('rm-agent-draft .label')).toBeNull();
    });

    it('shows no draft once the run failed', async () => {
      const fixture = await render({
        run: planningRun({
          status: 'Failed',
          stage: 'DecomposingTasks',
          failure: { code: 'ModelUnavailable', message: 'The model is not available.' },
        }),
        draftLines: [],
      });

      expect(root(fixture).querySelector('rm-agent-draft')).toBeNull();
      expect(root(fixture).textContent).toContain('The model is not available.');
    });
  });

  describe('while running', () => {
    it('shows the analysis progress against the chunk total', async () => {
      const fixture = await render({ run: planningRun() });

      const bar = requireElement(root(fixture), 'progress', HTMLProgressElement);
      expect(bar.value).toBe(3);
      expect(bar.max).toBe(10);
      expect(bar.getAttribute('aria-label')).toBe('Analysis progress');
      expect(root(fixture).textContent).toContain('3 of 10 parts');
      expect(root(fixture).textContent).toContain('Planning is running');
    });

    it('says Preparing and shows no bar before the total is known', async () => {
      const fixture = await render({ run: planningRun({ chunkTotal: 0, chunksAnalysed: 0 }) });

      expect(root(fixture).textContent).toContain('Counting the document parts…');
      expect(root(fixture).querySelector('progress')).toBeNull();
    });

    it('shows the scope check as the running step while the analysis waits', async () => {
      const fixture = await render({ run: planningRun({ stage: 'CheckingScope', chunkTotal: 0 }) });

      const steps = Array.from(root(fixture).querySelectorAll('li')).map(
        (step) => step.textContent,
      );
      expect(steps[0]).toContain('Checking the documents describe one product to build…');
      expect(steps[1]).toContain('Analysing documents');
      expect(root(fixture).textContent).not.toContain('Counting the document parts');
    });

    it('shows the scope check as done once the analysis runs', async () => {
      const fixture = await render({ run: planningRun() });

      const first = root(fixture).querySelectorAll('li')[0].textContent;
      expect(first).toContain('Checking the documents describe one product to build');
      expect(first).not.toContain('…');
    });

    it('shows the designing stage', async () => {
      const fixture = await render({ run: planningRun({ stage: 'DesigningBlueprint' }) });

      expect(root(fixture).textContent).toContain('Designing the technology blueprint');
    });

    it('shows the blueprint as done and breaking the work into tasks as running', async () => {
      const fixture = await render({ run: planningRun({ stage: 'DecomposingTasks' }) });

      const text = root(fixture).textContent;
      expect(text).toContain('Blueprint approved');
      expect(text).toContain('Breaking the work into tasks…');
      expect(text).toContain('Assigning people within capacity');
      expect(text).not.toContain('Analysing documents');
    });

    it('shows the tasks as done and assigning people as running', async () => {
      const fixture = await render({ run: planningRun({ stage: 'AllocatingCapacity' }) });

      const text = root(fixture).textContent;
      expect(text).toContain('Breaking the work into tasks');
      expect(text).not.toContain('Breaking the work into tasks…');
      expect(text).toContain('Assigning people within capacity…');
    });

    it('shows assigning as done and the gaps and risks review as running', async () => {
      const fixture = await render({
        run: planningRun({ stage: 'ReviewingRisks' }),
        draftLines: ['R1 has no Angular holder'],
      });

      const text = root(fixture).textContent;
      expect(text).toContain('Assigning people within capacity');
      expect(text).not.toContain('Assigning people within capacity…');
      expect(text).toContain('Reviewing gaps and risks…');
      expect(root(fixture).querySelectorAll('rm-agent-draft')).toHaveLength(1);
      expect(root(fixture).querySelector('rm-agent-draft .label')?.textContent).toBe(
        'Gap & Risk Reviewer',
      );
    });

    it('lists the gaps and risks review as waiting while people are assigned', async () => {
      const fixture = await render({ run: planningRun({ stage: 'AllocatingCapacity' }) });

      const text = root(fixture).textContent;
      expect(text).toContain('Reviewing gaps and risks');
      expect(text).not.toContain('Reviewing gaps and risks…');
    });

    it('shows only the applying heading after a decision', async () => {
      const fixture = await render({ run: planningRun({ stage: 'ApplyingDecision' }) });

      expect(root(fixture).textContent).toContain('Applying your decision…');
      expect(root(fixture).querySelector('.stages')).toBeNull();
    });

    it.each<[StreamState, string]>([
      ['live', 'Live updates on.'],
      ['reconnecting', 'Reconnecting to live progress…'],
      ['lost', 'Live progress lost. The run is still going.'],
    ])('says %s in words', async (streamState, words) => {
      const fixture = await render({ run: planningRun(), streamState });

      expect(root(fixture).textContent).toContain(words);
    });

    it('offers Refresh status only after the stream is lost', async () => {
      const live = await render({ run: planningRun() });
      const lost = await render({ run: planningRun(), streamState: 'lost' });
      let requested = 0;
      lost.componentInstance.refreshRequested.subscribe(() => requested++);

      button(lost, 'Refresh status')?.click();

      expect(button(live, 'Refresh status')).toBeUndefined();
      expect(requested).toBe(1);
    });
  });

  describe('when failed', () => {
    const failed = (overrides: Partial<PlanningRun> = {}): PlanningRun =>
      planningRun({
        status: 'Failed',
        failure: { code: 'LlmUnavailable', message: 'The model did not answer.' },
        canRetry: true,
        ...overrides,
      });

    it('shows the failure as an alert with Retry', async () => {
      const fixture = await render({ run: failed() });
      let retried = 0;
      fixture.componentInstance.retryRequested.subscribe(() => retried++);

      button(fixture, 'Retry')?.click();

      const alert = requireElement(root(fixture), '[role="alert"]', HTMLElement);
      expect(alert.textContent).toContain('Planning failed');
      expect(alert.textContent).toContain('The model did not answer.');
      expect(retried).toBe(1);
      expect(button(fixture, 'Start new run')).toBeUndefined();
    });

    it('announces a failed Retry as an alert', async () => {
      const fixture = await render({ run: failed(), error: 'Retry failed.' });

      const alerts = Array.from(root(fixture).querySelectorAll('p.error[role="alert"]'));
      expect(alerts.map((alert) => alert.textContent)).toEqual(['Error: Retry failed. ']);
    });

    it.each([
      ['the run cannot be retried', failed({ canRetry: false }), false],
      [
        'the checkpoint cannot be resumed',
        failed({ failure: { code: 'CheckpointNotResumable', message: 'Gone.' } }),
        false,
      ],
      ['the API refused the retry', failed(), true],
    ])('offers Start new run instead of Retry when %s', async (_name, run, notResumable) => {
      const fixture = await render({ run, notResumable });
      let started = 0;
      fixture.componentInstance.startNewRequested.subscribe(() => started++);

      button(fixture, 'Start new run')?.click();

      expect(button(fixture, 'Retry')).toBeUndefined();
      expect(root(fixture).textContent).toContain('This run cannot be resumed. Start a new run.');
      expect(started).toBe(1);
    });

    it('shows the error of the last action', async () => {
      const fixture = await render({ run: failed(), error: 'Could not retry. Try again.' });

      expect(root(fixture).textContent).toContain('Could not retry. Try again.');
    });
  });

  it('says the documents need more detail and links to Documents, without an alert', async () => {
    const fixture = await render({
      run: clarifiedRun(),
    });

    expect(requireElement(root(fixture), 'h3', HTMLHeadingElement).textContent.trim()).toBe(
      'Planning needs more detail',
    );
    expect(root(fixture).textContent).toContain(
      'The documents do not yet describe something to build.',
    );
    const link = requireElement(root(fixture), 'a', HTMLAnchorElement);
    expect(link.textContent.trim()).toBe('Go to Documents');
    expect(link.getAttribute('href')).toBe('/projects/' + planningRun().projectId + '/documents');
    expect(root(fixture).querySelector('[role="alert"]')).toBeNull();
    expect(button(fixture, 'Start new run')).toBeUndefined();
  });

  it.each([
    ['DifferentProducts', 'The documents describe different products.'],
    ['ConflictingDocuments', 'The documents contradict each other.'],
  ] as const)('words the %s stop and still links to Documents', async (reason, message) => {
    const run = clarifiedRun();
    const fixture = await render({
      run: {
        ...run,
        clarification: { ...(run.clarification ?? { summary: '', questions: [] }), reason },
      },
    });

    expect(requireElement(root(fixture), 'h3', HTMLHeadingElement).textContent.trim()).toBe(
      'Planning stopped',
    );
    expect(root(fixture).textContent).toContain(message);
    expect(requireElement(root(fixture), 'a', HTMLAnchorElement).textContent.trim()).toBe(
      'Go to Documents',
    );
  });

  it('explains a run from before blueprint review and offers a new run', async () => {
    const fixture = await render({ run: planningRun({ status: 'Completed' }) });

    expect(root(fixture).textContent).toContain(
      'This run was created before blueprint review existed.',
    );
    expect(button(fixture, 'Start new run')).toBeDefined();
  });

  it('moves focus to its heading', async () => {
    const fixture = await render({ run: planningRun() });

    fixture.componentInstance.focusHeading();

    expect(document.activeElement).toBe(requireElement(root(fixture), 'h3', HTMLHeadingElement));
  });

  describe('warnings', () => {
    it.each(['Running', 'Failed'] as const)('shows them in a %s run', async (status) => {
      const fixture = await render({
        run: planningRun({
          status,
          failure: status === 'Failed' ? { code: 'X', message: 'Broke.' } : null,
          warnings: [planningWarning()],
        }),
      });

      expect(root(fixture).querySelector('ul[aria-label="Run warnings"]')?.textContent).toContain(
        'External documentation was unavailable',
      );
    });

    it('shows nothing extra when the run has none', async () => {
      const fixture = await render({ run: planningRun() });

      expect(root(fixture).querySelector('rm-run-warnings ul')).toBeNull();
    });
  });
});
