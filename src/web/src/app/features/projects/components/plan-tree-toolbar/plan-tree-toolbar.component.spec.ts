import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { requireElement } from '../../../../shared/ui/testing/dom.testing';
import { PlanTreeToolbarComponent } from './plan-tree-toolbar.component';

describe('PlanTreeToolbarComponent', () => {
  let fixture: ComponentFixture<PlanTreeToolbarComponent>;
  let events: string[];

  function root(): HTMLElement {
    return fixture.nativeElement as HTMLElement;
  }

  function buttonNamed(name: string): HTMLButtonElement {
    return requireElement(root(), `button[aria-label="${name}"]`, HTMLButtonElement);
  }

  beforeEach(async () => {
    fixture = TestBed.createComponent(PlanTreeToolbarComponent);
    events = [];
    fixture.componentInstance.expandAll.subscribe(() => events.push('expandAll'));
    fixture.componentInstance.collapseAll.subscribe(() => events.push('collapseAll'));
    await fixture.whenStable();
  });

  it('renders the Plan breakdown heading and a group labelled by it', () => {
    const heading = requireElement(root(), 'h3', HTMLElement);
    const group = requireElement(root(), '[role="group"]', HTMLElement);

    expect(heading.textContent.trim()).toBe('Plan breakdown');
    expect(group.getAttribute('aria-labelledby')).toBe(heading.id);
  });

  it('shows short visible text and names the scope in the accessible names', () => {
    expect(buttonNamed('Expand all epics and stories').textContent.trim()).toBe('Expand all');
    expect(buttonNamed('Collapse all epics').textContent.trim()).toBe('Collapse all');
  });

  it('emits expandAll once when Expand all is clicked', () => {
    buttonNamed('Expand all epics and stories').click();

    expect(events).toEqual(['expandAll']);
  });

  it('emits collapseAll once when Collapse all is clicked', () => {
    buttonNamed('Collapse all epics').click();

    expect(events).toEqual(['collapseAll']);
  });
});
