import { TestBed } from '@angular/core/testing';
import { toEpicDetails } from '../../data-access/plan-node-details';
import { planVersion } from '../../testing/planning.testing';
import { EpicDetailsComponent } from './epic-details.component';

describe('EpicDetailsComponent', () => {
  async function render(index: number): Promise<HTMLElement> {
    const fixture = TestBed.createComponent(EpicDetailsComponent);
    fixture.componentRef.setInput('epic', toEpicDetails(planVersion().epics[index]));
    const root = fixture.nativeElement as HTMLElement;
    document.body.append(root);
    await fixture.whenStable();
    return root;
  }

  afterEach(() => {
    document.body.replaceChildren();
  });

  function facts(root: HTMLElement): Map<string, string> {
    const terms = Array.from(root.querySelectorAll('dt')).map((term) => term.textContent.trim());
    const details = Array.from(root.querySelectorAll('dd')).map((detail) =>
      detail.textContent.replace(/\s+/g, ' ').trim(),
    );
    return new Map(terms.map((term, index) => [term, details[index]]));
  }

  it('names the epic in a heading and lists its roll-up and its people', async () => {
    const root = await render(0);

    expect(root.querySelector('h3')?.textContent).toBe('E1 Foundations');
    expect(facts(root).get('Stories')).toBe('2');
    expect(facts(root).get('Tasks')).toBe('2');
    expect(facts(root).get('People')).toContain('Anna Berg');
    expect(facts(root).get('People')).toContain('Ben Cole');
  });

  it('marks a count with a gap with a warning icon', async () => {
    const root = await render(1);

    expect(root.querySelectorAll('dd.gap rm-icon').length).toBeGreaterThan(0);
  });

  it('moves focus to the heading', async () => {
    const fixture = TestBed.createComponent(EpicDetailsComponent);
    fixture.componentRef.setInput('epic', toEpicDetails(planVersion().epics[0]));
    document.body.append(fixture.nativeElement as HTMLElement);
    await fixture.whenStable();

    fixture.componentInstance.focusHeading();

    expect(document.activeElement?.tagName).toBe('H3');
  });
});
