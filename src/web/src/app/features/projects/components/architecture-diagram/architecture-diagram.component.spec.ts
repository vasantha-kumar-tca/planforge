import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { requireElement } from '../../../../shared/ui/testing/dom.testing';
import {
  type ArchitectureView,
  type ChoiceSwap,
  type TechChoice,
} from '../../models/planning.model';
import { groceryArchitecture, groceryChoices } from '../../testing/grocery-architecture.testing';
import { ARCHITECTURE_LAYOUT } from './architecture-layout.token';
import { ArchitectureDiagramComponent } from './architecture-diagram.component';

const swap: ChoiceSwap = {
  layer: 'Backend API',
  technology: 'Spring Boot',
  skillName: 'Java',
  mandatedSwapConfirmed: false,
};

describe('ArchitectureDiagramComponent', () => {
  async function render(
    inputs: Record<string, unknown> = {},
  ): Promise<ComponentFixture<ArchitectureDiagramComponent>> {
    const fixture = TestBed.createComponent(ArchitectureDiagramComponent);
    fixture.componentRef.setInput('view', groceryArchitecture);
    fixture.componentRef.setInput('choices', groceryChoices);
    for (const [name, value] of Object.entries(inputs)) {
      fixture.componentRef.setInput(name, value);
    }
    await fixture.whenStable();
    fixture.detectChanges();
    return fixture;
  }

  function root(fixture: ComponentFixture<unknown>): HTMLElement {
    return fixture.nativeElement as HTMLElement;
  }

  function tiles(fixture: ComponentFixture<unknown>): HTMLButtonElement[] {
    return Array.from(root(fixture).querySelectorAll<HTMLButtonElement>('button.node'));
  }

  function tileNamed(fixture: ComponentFixture<unknown>, name: string): HTMLButtonElement {
    const found = tiles(fixture).find((button) => button.textContent.includes(name));
    if (found === undefined) {
      throw new Error(`No tile named ${name}.`);
    }
    return found;
  }

  function text(element: Element): string {
    return element.textContent.replace(/\s+/g, ' ').trim();
  }

  function toggle(fixture: ComponentFixture<unknown>): HTMLButtonElement {
    return requireElement(root(fixture), 'h2 button', HTMLButtonElement);
  }

  it('is open on load, under a Solution view heading button with the counts as a hint', async () => {
    const fixture = await render();

    const button = toggle(fixture);
    expect(text(requireElement(button, '.title', HTMLElement))).toBe('Solution view');
    expect(text(button)).toContain('10 containers, 14 connections');
    expect(button.getAttribute('aria-expanded')).toBe('true');
    const body = requireElement(root(fixture), '.body', HTMLElement).closest('[hidden]');
    expect(body).toBeNull();
  });

  it('hides the diagram when closed and draws it again unchanged when reopened', async () => {
    const fixture = await render();
    const before = tiles(fixture).length;

    toggle(fixture).click();
    fixture.detectChanges();
    expect(toggle(fixture).getAttribute('aria-expanded')).toBe('false');
    expect(
      requireElement(root(fixture), '.scroll', HTMLElement).closest('[hidden]'),
    ).not.toBeNull();

    toggle(fixture).click();
    fixture.detectChanges();

    expect(toggle(fixture).getAttribute('aria-expanded')).toBe('true');
    expect(tiles(fixture)).toHaveLength(before);
  });

  it('scrolls horizontally inside a focusable, named region', async () => {
    const fixture = await render();

    const region = requireElement(root(fixture), '.scroll', HTMLElement);
    expect(region.getAttribute('role')).toBe('region');
    expect(region.getAttribute('tabindex')).toBe('0');
    expect(region.getAttribute('aria-label')).toBe('Architecture diagram');
  });

  it('shows a loading note until ELK has placed the diagram', () => {
    const fixture = TestBed.createComponent(ArchitectureDiagramComponent);
    fixture.componentRef.setInput('view', groceryArchitecture);
    fixture.componentRef.setInput('choices', groceryChoices);
    fixture.detectChanges();

    expect(text(requireElement(root(fixture), '.state[role="status"]', HTMLElement))).toBe(
      'Drawing the diagram…',
    );
  });

  it('draws one tile button per container with the logo, name, technology and an accessible name', async () => {
    const fixture = await render();

    expect(tiles(fixture)).toHaveLength(10);
    const backend = tileNamed(fixture, 'Backend API');
    expect(backend.getAttribute('aria-label')).toBe('Backend API, ASP.NET Core, Preferred');
    expect(text(backend)).toContain('ASP.NET Core');
    expect(backend.querySelector('rm-tech-logo svg')).not.toBeNull();
    expect(root(fixture).querySelectorAll('.node:not(button)')).toHaveLength(4);
  });

  it('shows a potential gap as a visible Gap pill and in the accessible name', async () => {
    const fixture = await render();

    const notifications = tileNamed(fixture, 'Notifications');
    expect(notifications.getAttribute('aria-label')).toBe(
      'Notifications, Azure Functions, Gap, Preferred',
    );
    expect(text(requireElement(notifications, '.gap-pill', HTMLElement))).toBe('Gap');
    expect(tileNamed(fixture, 'Frontend').querySelector('.gap-pill')).toBeNull();
  });

  it('shows the origin as an icon badge with the word as its tooltip', async () => {
    const mandated: TechChoice[] = groceryChoices.map((choice) =>
      choice.layer === 'Database' ? { ...choice, origin: 'Mandated' } : choice,
    );
    const fixture = await render({ choices: mandated });

    const badge = requireElement(tileNamed(fixture, 'Database'), '.badge', HTMLElement);
    expect(badge.getAttribute('title')).toBe('Mandated');
    expect(badge.querySelector('svg')?.getAttribute('aria-hidden')).toBe('true');
    expect(tileNamed(fixture, 'Database').getAttribute('aria-label')).toContain('Mandated');
  });

  it('shows a pending swap as the new technology with Your choice and no gap', async () => {
    const fixture = await render({ swaps: [swap] });

    const backend = tileNamed(fixture, 'Backend API');
    expect(backend.getAttribute('aria-label')).toBe(
      'Backend API, Spring Boot, Your choice, swap pending',
    );
    expect(text(backend)).toContain('Spring Boot');
    expect(backend.querySelector('.badge')?.getAttribute('title')).toBe('Your choice');
  });

  it('emits the layer when a tile is clicked, and nothing for a person', async () => {
    const fixture = await render();
    const emitted: string[] = [];
    fixture.componentInstance.containerActivated.subscribe((layer) => emitted.push(layer));

    tileNamed(fixture, 'Frontend').click();
    // A button turns Enter and Space into a click; the browser does it, so the spec clicks.
    tileNamed(fixture, 'Database').dispatchEvent(new MouseEvent('click', { bubbles: true }));

    expect(emitted).toEqual(['Frontend', 'Database']);
  });

  it('marks the highlighted tile as pressed and announces it', async () => {
    const fixture = await render({ highlightedLayer: 'Database' });

    expect(tileNamed(fixture, 'Database').getAttribute('aria-pressed')).toBe('true');
    expect(tileNamed(fixture, 'Frontend').getAttribute('aria-pressed')).toBe('false');
    expect(
      text(requireElement(root(fixture), '.visually-hidden[role="status"]', HTMLElement)),
    ).toBe('Selected Database: PostgreSQL');
  });

  it('does not draw a container whose layer is not in the choices', async () => {
    const fixture = await render({
      choices: groceryChoices.filter((choice) => choice.layer !== 'Cache'),
    });

    expect(tiles(fixture)).toHaveLength(9);
  });

  it('draws tier boxes inside the boundary and one numbered marker per arrow', async () => {
    const fixture = await render();

    expect(root(fixture).querySelectorAll('rect.tier')).toHaveLength(3);
    expect(root(fixture).querySelectorAll('rect.boundary')).toHaveLength(1);
    const numbers = Array.from(root(fixture).querySelectorAll('text.step-number')).map(text);
    expect(numbers).toEqual(Array.from({ length: 14 }, (_, index) => String(index + 1)));
    expect(root(fixture).querySelector('svg.lines')?.getAttribute('aria-hidden')).toBe('true');
    expect(text(root(fixture))).toContain('Proposed solution');
    expect(text(root(fixture))).toContain('Clients');
  });

  it('explains origins, the gap pill and the step marker in the Key', async () => {
    const fixture = await render();

    const key = text(requireElement(root(fixture), '.key', HTMLElement));
    for (const word of ['Mandated', 'Preferred', 'Pool-aligned', 'Recommended', 'Your choice']) {
      expect(key).toContain(word);
    }
    expect(key).toContain('Potential skill gap');
    expect(key).toContain('Step in the flow list');
  });

  it('lists the flow in step order with names and drops an arrow to a missing part', async () => {
    const view: ArchitectureView = {
      ...groceryArchitecture,
      relationships: [
        ...groceryArchitecture.relationships,
        { fromId: 'C1', toId: 'MISSING', label: 'Dropped', step: 15 },
      ],
    };
    const fixture = await render({ view });

    const steps = Array.from(root(fixture).querySelectorAll('.steps li')).map(text);
    expect(steps).toHaveLength(14);
    expect(steps[0]).toBe('1 Customer → Frontend: Places orders');
    expect(text(root(fixture))).not.toContain('Dropped');
    expect(text(requireElement(root(fixture), '.caption-text', HTMLElement))).toBe(
      '10 containers, 2 people, 2 external systems, 14 connections. The connections are listed below in step order.',
    );
  });

  it('shows the legacy note only for a blueprint made before diagrams', async () => {
    const legacy = await render({ view: { ...groceryArchitecture, legacy: true } });
    const modern = await render();

    expect(text(root(legacy))).toContain(
      'Made before diagrams: people and connections are not shown.',
    );
    expect(text(root(modern))).not.toContain('Made before diagrams');
  });

  it('names the scrollable region', async () => {
    const fixture = await render();

    const region = requireElement(root(fixture), '[role="region"]', HTMLElement);
    expect(region.getAttribute('aria-label')).toBe('Architecture diagram');
    expect(region.getAttribute('tabindex')).toBe('0');
  });

  it('says the diagram could not be drawn and still lists the flow when the layout fails', async () => {
    TestBed.overrideProvider(ARCHITECTURE_LAYOUT, {
      useValue: () => Promise.reject(new Error('ELK failed')),
    });

    const fixture = await render();

    expect(text(requireElement(root(fixture), '.state[role="alert"]', HTMLElement))).toBe(
      'The diagram could not be drawn. The flow list and the table below hold the same information.',
    );
    expect(tiles(fixture)).toHaveLength(0);
    expect(root(fixture).querySelectorAll('.steps li')).toHaveLength(14);
  });
});
