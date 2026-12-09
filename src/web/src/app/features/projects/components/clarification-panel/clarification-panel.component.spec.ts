import { TestBed } from '@angular/core/testing';
import { type PlanningClarification } from '../../models/planning.model';
import { ClarificationPanelComponent } from './clarification-panel.component';

describe('ClarificationPanelComponent', () => {
  async function render(clarification: PlanningClarification): Promise<HTMLElement> {
    const fixture = TestBed.createComponent(ClarificationPanelComponent);
    fixture.componentRef.setInput('clarification', clarification);
    await fixture.whenStable();
    return fixture.nativeElement as HTMLElement;
  }

  afterEach(() => {
    document.body.replaceChildren();
  });

  it('shows the heading, the summary, the questions in order and the next step', async () => {
    const root = await render({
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
