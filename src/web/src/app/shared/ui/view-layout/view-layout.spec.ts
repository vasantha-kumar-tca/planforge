import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { ViewLayout } from './view-layout';

@Component({
  imports: [ViewLayout],
  template: `
    <rm-view>
      <h1 rmViewHeader>Projects</h1>
      <p rmViewSummary>3 projects</p>
      <div rmViewFilters>Filters</div>
      <p>Rows</p>
      <aside rmViewPanel>Panel</aside>
      <div rmViewActions>Actions</div>
    </rm-view>
  `,
})
class Host {}

describe('ViewLayout', () => {
  async function render(): Promise<HTMLElement> {
    const fixture = TestBed.createComponent(Host);
    await fixture.whenStable();
    return fixture.nativeElement as HTMLElement;
  }

  it('renders exactly one scroll root, and it holds the content', async () => {
    const element = await render();

    const roots = element.querySelectorAll('[data-scroll-root]');
    expect(roots).toHaveLength(1);
    expect(roots[0].textContent.trim()).toBe('Rows');
  });

  it('keeps the other slots outside the scroll root', async () => {
    const element = await render();
    const root = element.querySelector('[data-scroll-root]');

    for (const selector of [
      'h1',
      'aside',
      '[rmViewActions]',
      '[rmViewSummary]',
      '[rmViewFilters]',
    ]) {
      expect(root?.contains(element.querySelector(selector))).toBe(false);
    }
  });

  it('puts each projected slot in its own grid row', async () => {
    const element = await render();

    expect(element.querySelector('.header h1')).not.toBeNull();
    expect(element.querySelector('.summary p')).not.toBeNull();
    expect(element.querySelector('.actions [rmViewActions]')).not.toBeNull();
  });

  it('leaves unused slots empty so they take no room', async () => {
    const element = await render();

    expect(element.querySelector('.tabs')?.childElementCount).toBe(0);
    expect(element.querySelector('.error')?.childElementCount).toBe(0);
  });
});
