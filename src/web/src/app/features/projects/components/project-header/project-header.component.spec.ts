import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { requireElement } from '../../../../shared/ui/testing/dom.testing';
import { ProjectHeaderComponent } from './project-header.component';

describe('ProjectHeaderComponent', () => {
  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideRouter([])] });
  });

  function render(name: string, durationWeeks: number): ComponentFixture<ProjectHeaderComponent> {
    const fixture = TestBed.createComponent(ProjectHeaderComponent);
    fixture.componentRef.setInput('name', name);
    fixture.componentRef.setInput('durationWeeks', durationWeeks);
    fixture.componentRef.setInput('documentCount', 2);
    return fixture;
  }

  it('shows the project name as the page heading and its duration', async () => {
    const fixture = render('Payments revamp', 12);
    await fixture.whenStable();

    const root = fixture.nativeElement as HTMLElement;
    expect(requireElement(root, 'h1', HTMLHeadingElement).textContent).toBe('Payments revamp');
    expect(root.textContent).toContain('12 weeks · 2 documents');
    expect(requireElement(root, 'a', HTMLAnchorElement).textContent).toContain('Back to projects');
  });

  it('uses the singular for one week', async () => {
    const fixture = render('Spike', 1);
    await fixture.whenStable();

    const root = fixture.nativeElement as HTMLElement;
    expect(root.textContent).toContain('1 week');
    expect(root.textContent).not.toContain('1 weeks');
  });

  it('names the project on the Edit button and asks to edit when pressed', async () => {
    const fixture = render('Payments revamp', 12);
    await fixture.whenStable();
    const requested = vi.fn();
    fixture.componentInstance.editRequested.subscribe(requested);

    const edit = requireElement(fixture.nativeElement as HTMLElement, 'button', HTMLButtonElement);
    edit.click();

    expect(edit.getAttribute('aria-label')).toBe('Edit project Payments revamp');
    expect(requested).toHaveBeenCalledOnce();
  });

  it('opens the Edit tooltip leftwards so it stays on screen at the right edge', async () => {
    const fixture = render('Payments revamp', 12);
    await fixture.whenStable();

    const tooltip = requireElement(fixture.nativeElement as HTMLElement, '.tooltip', HTMLElement);

    expect(tooltip.classList.contains('align-end')).toBe(true);
  });

  it('can move focus to the heading and to the Edit button', async () => {
    const fixture = render('Payments revamp', 12);
    await fixture.whenStable();
    const root = fixture.nativeElement as HTMLElement;
    document.body.append(root);

    fixture.componentInstance.focusHeading();
    expect(document.activeElement).toBe(requireElement(root, 'h1', HTMLHeadingElement));

    fixture.componentInstance.focusEdit();
    expect(document.activeElement).toBe(requireElement(root, 'button', HTMLButtonElement));
    root.remove();
  });
});
