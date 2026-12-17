import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { requireElement } from '../../../../shared/ui/testing/dom.testing';
import { ArchitectureToolingComponent } from './architecture-tooling.component';
import { type ToolingItem } from './architecture-tooling.model';

function item(overrides: Partial<ToolingItem>): ToolingItem {
  return {
    id: 'CI/CD',
    layer: 'CI/CD',
    technology: 'GitHub Actions',
    group: 'SourceAndCiCd',
    origin: 'Preferred',
    potentialGap: false,
    ...overrides,
  };
}

const items: ToolingItem[] = [
  item({
    id: 'Security scanning',
    layer: 'Security scanning',
    technology: 'Trivy',
    group: 'Security',
    origin: 'Recommended',
  }),
  item({}),
  item({
    id: 'Unit testing',
    layer: 'Unit testing',
    technology: 'xUnit',
    group: 'Testing',
    origin: 'PoolAligned',
    potentialGap: true,
  }),
  item({
    id: 'Hosting',
    layer: 'Hosting',
    technology: 'Azure App Service',
    group: 'HostingAndOps',
    origin: null,
  }),
];

describe('ArchitectureToolingComponent', () => {
  function render(
    inputs: { items?: ToolingItem[]; highlightedId?: string | null } = {},
  ): ComponentFixture<ArchitectureToolingComponent> {
    const fixture = TestBed.createComponent(ArchitectureToolingComponent);
    fixture.componentRef.setInput('items', inputs.items ?? items);
    if (inputs.highlightedId !== undefined) {
      fixture.componentRef.setInput('highlightedId', inputs.highlightedId);
    }
    fixture.detectChanges();
    return fixture;
  }

  function root(fixture: ComponentFixture<unknown>): HTMLElement {
    return fixture.nativeElement as HTMLElement;
  }

  function text(element: Element): string {
    return element.textContent.replace(/\s+/g, ' ').trim();
  }

  it('titles the list with the count and groups the items in the fixed order, hiding empty groups', () => {
    const fixture = render();

    expect(text(requireElement(root(fixture), 'h3', HTMLElement))).toBe('Delivery tooling (4)');
    const groups = Array.from(root(fixture).querySelectorAll('h4')).map(text);
    expect(groups).toEqual(['Source and CI/CD', 'Testing', 'Hosting and operations', 'Security']);
  });

  it('is collapsed by default, with the heading in its summary and the groups as a hint', () => {
    const fixture = render();

    const details = requireElement(root(fixture), 'details', HTMLDetailsElement);
    expect(details.open).toBe(false);
    const summary = requireElement(details, 'summary', HTMLElement);
    expect(text(requireElement(summary, 'h3', HTMLElement))).toBe('Delivery tooling (4)');
    expect(text(summary)).toContain('Source and CI/CD, Testing, Hosting and operations, Security');
    expect(text(requireElement(root(fixture), 'section', HTMLElement))).toBeTruthy();
  });

  it('shows technology, layer or gap, and names each button with its origin', () => {
    const fixture = render();

    const buttons = Array.from(root(fixture).querySelectorAll<HTMLButtonElement>('button.tool'));
    const names = buttons.map((button) => button.getAttribute('aria-label'));
    expect(names).toEqual([
      'GitHub Actions, CI/CD, Preferred',
      'xUnit, Gap, Unit testing, Pool-Aligned',
      'Azure App Service, Hosting, Your choice',
      'Trivy, Security scanning, Recommended',
    ]);
    expect(text(buttons[0])).toBe('GitHub Actions CI/CD');
    expect(text(buttons[1])).toBe('xUnit Gap · Unit testing');
    expect(buttons[2].querySelector('.origin')?.getAttribute('title')).toBe('Your choice');
  });

  it('emits the id when a button is pressed and marks the highlighted one', () => {
    const fixture = render({ highlightedId: 'Hosting' });
    const emitted: string[] = [];
    fixture.componentInstance.selected.subscribe((id) => emitted.push(id));
    const buttons = Array.from(root(fixture).querySelectorAll<HTMLButtonElement>('button.tool'));

    buttons[0].click();

    expect(emitted).toEqual(['CI/CD']);
    expect(buttons.map((button) => button.getAttribute('aria-pressed'))).toEqual([
      'false',
      'false',
      'true',
      'false',
    ]);
  });

  it('draws nothing when there is no tooling', () => {
    const fixture = render({ items: [] });

    expect(text(root(fixture))).toBe('');
  });
});
