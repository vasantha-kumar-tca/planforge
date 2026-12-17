import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { requireElement } from '../../../../shared/ui/testing/dom.testing';
import { type ContextItem, type FlowLine } from './architecture-flow-list.model';
import { ArchitectureFlowListComponent } from './architecture-flow-list.component';

const steps: FlowLine[] = [
  { step: 1, from: 'Customer', to: 'Frontend', label: 'Places orders' },
  { step: 2, from: 'Backend API', to: 'Payment gateway', label: 'Charges cards' },
];

const person: ContextItem = {
  id: 'P1',
  name: 'Customer',
  description: 'Orders groceries.',
  evidence: [
    {
      evidenceId: 'E1',
      quote: 'Customers order online.',
      documentName: 'spec.pdf',
      location: 'Page 1',
    },
  ],
};

const external: ContextItem = {
  id: 'X1',
  name: 'Payment gateway',
  description: 'Takes card payments.',
  evidence: [],
};

describe('ArchitectureFlowListComponent', () => {
  function render(
    inputs: { steps?: FlowLine[]; people?: ContextItem[]; externalSystems?: ContextItem[] } = {},
  ): ComponentFixture<ArchitectureFlowListComponent> {
    const fixture = TestBed.createComponent(ArchitectureFlowListComponent);
    fixture.componentRef.setInput('steps', inputs.steps ?? steps);
    fixture.componentRef.setInput('people', inputs.people ?? [person]);
    fixture.componentRef.setInput('externalSystems', inputs.externalSystems ?? [external]);
    fixture.detectChanges();
    return fixture;
  }

  function root(fixture: ComponentFixture<unknown>): HTMLElement {
    return fixture.nativeElement as HTMLElement;
  }

  function text(element: Element): string {
    return element.textContent.replace(/\s+/g, ' ').trim();
  }

  it('lists every step as "n From → To: label" under a heading with the count', () => {
    const fixture = render();

    expect(text(requireElement(root(fixture), 'h3', HTMLElement))).toBe('Flow (2 connections)');
    const items = Array.from(root(fixture).querySelectorAll('.steps li')).map(text);
    expect(items).toEqual([
      '1 Customer → Frontend: Places orders',
      '2 Backend API → Payment gateway: Charges cards',
    ]);
  });

  it('keeps people and external systems closed until the toggle is pressed', () => {
    const fixture = render();
    const toggle = requireElement(root(fixture), '.toggle', HTMLButtonElement);

    expect(text(toggle)).toBe('People and external systems (1 people, 1 external systems)');
    expect(toggle.getAttribute('aria-expanded')).toBe('false');
    expect(
      requireElement(root(fixture), `#${toggle.getAttribute('aria-controls') ?? ''}`, HTMLElement)
        .hidden,
    ).toBe(true);

    toggle.click();
    fixture.detectChanges();

    expect(toggle.getAttribute('aria-expanded')).toBe('true');
    const opened = text(
      requireElement(root(fixture), `#${toggle.getAttribute('aria-controls') ?? ''}`, HTMLElement),
    );
    expect(opened).toContain('Customer: Orders groceries.');
    expect(opened).toContain('Customers order online.');
    expect(opened).toContain('Payment gateway: Takes card payments.');
  });

  it('says so when there are no connections and hides the toggle without people or systems', () => {
    const fixture = render({ steps: [], people: [], externalSystems: [] });

    expect(text(root(fixture))).toContain('No connections were proposed.');
    expect(root(fixture).querySelector('.toggle')).toBeNull();
  });
});
