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

  it('lists the roll-up and has no people list', async () => {
    const root = await render(0);

    expect(facts(root).get('Stories')).toBe('2');
    expect(facts(root).get('Tasks')).toBe('2');
    expect(facts(root).has('People')).toBe(false);
  });

  it('lists its stories in a table and asks for one on click', async () => {
    const fixture = TestBed.createComponent(EpicDetailsComponent);
    fixture.componentRef.setInput('epic', toEpicDetails(planVersion().epics[0]));
    const requested: string[] = [];
    fixture.componentInstance.storyRequested.subscribe((id) => requested.push(id));
    const root = fixture.nativeElement as HTMLElement;
    document.body.append(root);
    await fixture.whenStable();

    root.querySelector<HTMLButtonElement>('tbody button')?.click();

    expect(root.querySelectorAll('tbody tr')).toHaveLength(2);
    expect(requested).toEqual(['S1.1']);
  });

  it('marks a count with a gap with a warning icon', async () => {
    const root = await render(1);

    expect(root.querySelectorAll('dd.gap rm-icon').length).toBeGreaterThan(0);
  });
});
