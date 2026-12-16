import { TestBed } from '@angular/core/testing';
import { type PlanningClarification } from '../../models/planning.model';
import { ClarificationPanelComponent } from './clarification-panel.component';

describe('ClarificationPanelComponent', () => {
  const base = { summary: 'S', questions: ['Q?'] };

  async function render(clarification: PlanningClarification): Promise<HTMLElement> {
    const fixture = TestBed.createComponent(ClarificationPanelComponent);
    fixture.componentRef.setInput('clarification', clarification);
    await fixture.whenStable();
    return fixture.nativeElement as HTMLElement;
  }

  afterEach(() => {
    document.body.replaceChildren();
  });

  it.each([
    [
      'NotBuildable',
      'Planning needs more detail',
      'Answer these in your documents:',
      'then start planning again',
    ],
    [
      'DifferentProducts',
      'The documents describe different products',
      'Decide before you plan again:',
      'project of their own',
    ],
    [
      'ConflictingDocuments',
      'The documents contradict each other',
      'Settle these in your documents:',
      'out of date',
    ],
  ] as const)('words the panel for the %s reason', async (reason, heading, lead, step) => {
    const root = await render({ ...base, reason });

    expect(root.querySelector('h3')?.textContent).toBe(heading);
    expect(root.textContent).toContain(lead);
    expect(root.textContent).toContain(step);
  });

  it('words the panel like a not-buildable run when the server sends a reason it does not know', async () => {
    const unknownReason = JSON.parse('"SomethingNew"') as PlanningClarification['reason'];

    const root = await render({ ...base, reason: unknownReason });

    expect(root.querySelector('h3')?.textContent).toBe('Planning needs more detail');
    expect(root.textContent).toContain('S');
  });

  it('shows long file names in the summary without breaking out of the panel', async () => {
    const name = `${'a'.repeat(255)}.pdf`;
    const root = await render({
      ...base,
      reason: 'DifferentProducts',
      summary: `Different: "${name}".`,
    });

    expect(root.textContent).toContain(name);
    expect(root.querySelector('section')?.getAttribute('aria-labelledby')).toBe(
      'clarification-heading',
    );
  });

  it('shows the heading, the summary, the questions in order and the next step', async () => {
    const root = await render({
      reason: 'NotBuildable',
      summary: 'The documents are a story about heartbreak.',
      questions: ['Which system should be built?', 'Who will use it?'],
    });

    expect(root.querySelector('h3')?.textContent).toBe('Planning needs more detail');
    expect(root.textContent).toContain('The documents are a story about heartbreak.');
    const items = Array.from(root.querySelectorAll('ol > li')).map((item) => item.textContent);
    expect(items).toEqual(['Which system should be built?', 'Who will use it?']);
    expect(root.textContent).toContain('then start planning again');
  });

  it('is a labelled region, is not an alert and shows model text as text, not as markup', async () => {
    const root = await render({
      reason: 'NotBuildable',
      summary: '<b>bold</b>',
      questions: ['<img src=x onerror=alert(1)>'],
    });

    const region = root.querySelector('section');
    expect(region?.getAttribute('aria-labelledby')).toBe('clarification-heading');
    expect(root.querySelector('[role="alert"]')).toBeNull();
    expect(root.querySelector('b')).toBeNull();
    expect(root.querySelector('img')).toBeNull();
    expect(root.textContent).toContain('<b>bold</b>');
  });
});
