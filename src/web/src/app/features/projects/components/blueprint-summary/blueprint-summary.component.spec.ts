import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { databaseChoice, techChoice } from '../../testing/planning.testing';
import { BlueprintSummaryComponent } from './blueprint-summary.component';

describe('BlueprintSummaryComponent', () => {
  async function render(
    inputs: Record<string, unknown> = {},
  ): Promise<ComponentFixture<BlueprintSummaryComponent>> {
    const fixture = TestBed.createComponent(BlueprintSummaryComponent);
    fixture.componentRef.setInput('choices', [
      techChoice({ potentialGap: true }),
      databaseChoice(),
    ]);
    for (const [name, value] of Object.entries(inputs)) {
      fixture.componentRef.setInput(name, value);
    }
    await fixture.whenStable();
    return fixture;
  }

  function items(fixture: ComponentFixture<unknown>): string[] {
    return Array.from((fixture.nativeElement as HTMLElement).querySelectorAll('li')).map((item) =>
      item.textContent.trim(),
    );
  }

  it('counts the technologies, gaps and what is left to review', async () => {
    const fixture = await render();

    expect(items(fixture)).toEqual(['2 technologies', '1 potential gap', '2 to review']);
  });

  it('says when everything is reviewed and how many swaps are pending', async () => {
    const fixture = await render({ reviewedCount: 2, swapCount: 1 });

    expect(items(fixture)).toEqual([
      '2 technologies',
      '1 potential gap',
      'All reviewed',
      '1 swap pending',
    ]);
  });

  it('marks the gap item with a warning icon', async () => {
    const fixture = await render();

    const gap = (fixture.nativeElement as HTMLElement).querySelector('li.gap');
    expect(gap?.querySelector('rm-icon')).not.toBeNull();
    expect(gap?.textContent).toContain('1 potential gap');
  });

  it('shows the approval date instead of the review counts for an approved blueprint', async () => {
    const fixture = await render({ approvedAt: '2026-03-04T10:00:00Z', reviewedCount: 1 });

    expect(items(fixture)).toEqual(['2 technologies', '1 potential gap', 'Approved on 4 Mar 2026']);
  });
});
