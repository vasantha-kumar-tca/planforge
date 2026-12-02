import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { type SummaryItem, SummaryItems } from './summary-items';

describe('SummaryItems', () => {
  async function render(items: readonly SummaryItem[]): Promise<HTMLElement> {
    const fixture: ComponentFixture<SummaryItems> = TestBed.createComponent(SummaryItems);
    fixture.componentRef.setInput('items', items);
    await fixture.whenStable();
    return fixture.nativeElement as HTMLElement;
  }

  it('lists the facts in order', async () => {
    const root = await render([
      { key: 'a', text: '3 tasks', icon: null },
      { key: 'b', text: '1 unassigned', icon: 'warning' },
    ]);

    expect(Array.from(root.querySelectorAll('li')).map((item) => item.textContent.trim())).toEqual([
      '3 tasks',
      '1 unassigned',
    ]);
  });

  it('marks only a gap fact with the warning icon', async () => {
    const root = await render([
      { key: 'a', text: '3 tasks', icon: null },
      { key: 'b', text: '1 unassigned', icon: 'warning' },
    ]);

    expect(root.querySelectorAll('rm-icon')).toHaveLength(1);
    expect(root.querySelector('li.gap rm-icon')).not.toBeNull();
  });

  it('marks a done fact with a check icon and no gap colour', async () => {
    const root = await render([{ key: 'a', text: '2 ready', icon: 'done' }]);

    expect(root.querySelectorAll('rm-icon')).toHaveLength(1);
    expect(root.querySelector('li.gap')).toBeNull();
  });
});
