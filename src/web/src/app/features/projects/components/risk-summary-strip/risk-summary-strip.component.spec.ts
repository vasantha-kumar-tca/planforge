import { TestBed } from '@angular/core/testing';
import { RiskSummaryStripComponent } from './risk-summary-strip.component';

describe('RiskSummaryStripComponent', () => {
  async function render(unassignableCount: number): Promise<HTMLElement> {
    const fixture = TestBed.createComponent(RiskSummaryStripComponent);
    fixture.componentRef.setInput('summary', {
      unassignableCount,
      overloadedCount: 0,
      busFactorCount: 1,
      bottleneckCount: 0,
    });
    await fixture.whenStable();
    return fixture.nativeElement as HTMLElement;
  }

  it('shows a count and a word for each of the four kinds', async () => {
    const host = await render(2);

    const items = Array.from(host.querySelectorAll('li')).map((li) => li.textContent.trim());

    expect(items).toEqual(['2 unassignable', '0 overloaded', '1 bus factor', '0 bottlenecks']);
  });

  it('shows the warning icon only beside a kind that has findings', async () => {
    const host = await render(2);

    const withIcon = Array.from(host.querySelectorAll('li'))
      .filter((li) => li.querySelector('rm-icon') !== null)
      .map((li) => li.textContent.trim());

    expect(withIcon).toEqual(['2 unassignable', '1 bus factor']);
  });
});
